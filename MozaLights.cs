using System.Runtime.InteropServices;

// MOZA Flight SDK 1.0.0.6 x64, moza.h (#pragma pack 1).
sealed class MozaLights : IDisposable
{
    const string Dll="MOZA_SDK.dll";
    [StructLayout(LayoutKind.Explicit,Size=16,Pack=1)]
    struct Value
    {
        [FieldOffset(0)] public int Kind;
        [FieldOffset(4)] public long Number;
        [FieldOffset(4)] public nint Items;
        [FieldOffset(12)] public uint Count;
    }
    [DllImport(Dll)] static extern int Moza_Initialize();
    [DllImport(Dll)] static extern void Moza_Shutdown();
    [DllImport(Dll)] static extern nint Moza_GetSdkVersionString();
    [DllImport(Dll)] static extern int Moza_DeviceGetList(nint devices,ref uint count);
    [DllImport(Dll)] static extern int Moza_DeviceOpen(uint id,out nint handle);
    [DllImport(Dll)] static extern int Moza_DeviceClose(nint handle);
    [DllImport(Dll)] static extern int Moza_DeviceParameterFetchSync(nint handle,int id,int timeout,out Value value);
    [DllImport(Dll)] static extern int Moza_DeviceParameterSetValueSync(nint handle,int id,ref Value value,int timeout,nint reply);
    [DllImport(Dll)] static extern void Moza_ValueDestroy(ref Value value);

    public static void Check()
    {
        if(Marshal.SizeOf<Value>()!=16) throw new Exception("Unexpected SDK value layout");
        try { Console.WriteLine("MOZA SDK "+Marshal.PtrToStringUTF8(Moza_GetSdkVersionString())); }
        catch(DllNotFoundException) { Console.WriteLine("Optional MOZA RGB SDK unavailable. Native RGB check skipped."); }
    }

    static List<(uint Id,string Name,int Type)> Devices()
    {
        uint count=0;
        var list=new List<(uint,string,int)>();
        if(Moza_DeviceGetList(0,ref count)!=0 || count==0 || count>128) return list;
        const int stride=349;
        nint data=Marshal.AllocHGlobal((int)count*stride);
        try
        {
            if(Moza_DeviceGetList(data,ref count)!=0) return list;
            for(int i=0;i<count;i++)
            {
                nint p=data+i*stride;
                if(Marshal.ReadInt32(p,328)!=2 || Marshal.ReadInt32(p,336)!=1) continue;
                list.Add(((uint)Marshal.ReadInt32(p),Marshal.PtrToStringUTF8(p+4,64).TrimEnd('\0'),Marshal.ReadInt32(p,332)));
            }
        }
        finally { Marshal.FreeHGlobal(data); }
        return list;
    }

    // Only touch documented RGB parameters with a readable, restorable value.
    sealed record Zone(nint Handle,int Id,Value[] Original)
    {
        public bool Dirty;
        public static Zone Read(nint handle,int id)
        {
            if(Moza_DeviceParameterFetchSync(handle,id,400,out var value)!=0) return null;
            try
            {
                if(value.Kind!=8 || value.Count!=(id==32?4:3) || value.Items==0) return null;
                var fields=new Value[value.Count];
                for(int i=0;i<fields.Length;i++)
                {
                    var item=Marshal.PtrToStructure<Value>(value.Items+16*i);
                    if(item.Kind is not (2 or 3) || item.Number is <0 or >255) return null;
                    fields[i]=item;
                }
                if(id==32 && fields[0].Number!=0) return null;
                return new(handle,id,fields);
            }
            finally { Moza_ValueDestroy(ref value); }
        }
        public bool Write(Color? color)
        {
            if(color==null && !Dirty) return true;
            var fields=Original.ToArray();
            if(color is Color c)
            {
                fields[^3].Number=c.R;
                fields[^2].Number=c.G;
                fields[^1].Number=c.B;
                Dirty=true;
            }
            var pin=GCHandle.Alloc(fields,GCHandleType.Pinned);
            try
            {
                Value v=new(){Kind=8,Count=(uint)fields.Length,Items=pin.AddrOfPinnedObject()};
                if(Moza_DeviceParameterSetValueSync(Handle,Id,ref v,350,0)!=0) return false;
                Dirty=color!=null;
                return true;
            }
            finally { pin.Free(); }
        }
    }

    readonly List<Zone> zones=new();
    readonly List<nint> handles=new();
    readonly AutoResetEvent wake=new(false);
    readonly Thread worker;
    volatile bool closing;
    internal sealed record Colors(Color? Base,Color? Grip);
    volatile Colors desired=new(null,null);
    volatile string report="Connecting to MOZA Device Service…";
    public string Report=>report;
    public MozaLights(bool panel,bool grip)
    {
        worker=new Thread(()=>Run(panel,grip)){IsBackground=true};
        worker.Start();
    }
    public void Set(Colors next)
    {
        if(next!=desired) { desired=next; wake.Set(); }
    }
    static string ReadFfbEnable(nint handle)
    {
        // SDK Main_CtrlFfbEnable is read-only here. Never change the user's motor settings.
        if(Moza_DeviceParameterFetchSync(handle,312,400,out var value)!=0) return "";
        try
        {
            if(value.Kind is not (2 or 3 or 5)) return "";
            long flag=value.Kind==5 ? value.Number & 255 : value.Number;
            return flag switch {0=>" · MOZA FFB disabled",1=>" · MOZA FFB enabled",_=>""};
        }
        finally { Moza_ValueDestroy(ref value); }
    }
    void Run(bool panel,bool grip)
    {
        bool initialized=false;
        try
        {
            int error=Moza_Initialize();
            if(error!=0) { report=$"MOZA SDK error {error}. Check Device Service 1.1.0.0 or later."; return; }
            initialized=true;
            var devices=Devices();
            for(int i=0;i<8 && !closing && devices.Count==0;i++) { Thread.Sleep(150); devices=Devices(); }
            string Bind(int type,string label,int[] ids)
            {
                var matches=devices.Where(d=>d.Type==type && (type!=1 || Controllers.Matches(d.Name,""))).ToArray();
                if(matches.Length!=1) return $"{label}: {matches.Length} devices";
                if(Moza_DeviceOpen(matches[0].Id,out var h)!=0) return label+" unavailable";
                handles.Add(h);
                int start=zones.Count;
                foreach(int id in ids)
                {
                    if(closing) break;
                    var zone=Zone.Read(h,id);
                    if(zone!=null) zones.Add(zone);
                    if(id==32 && zone!=null) break;
                }
                return $"{label}: {zones.Count-start} RGB zones"+(type==1?ReadFfbEnable(h):"");
            }
            string a=panel?Bind(1,"AB6",[32,348,349,350]):"Base off";
            string b=grip?Bind(16,"Grip",[4028,4048]):"Grip off";
            report=a+" · "+b;
            Colors last=new(null,null);
            while(!closing && zones.Count>0)
            {
                var target=desired;
                if(target!=last)
                {
                    foreach(var z in zones)
                    {
                        if(closing || target!=desired) break;
                        if(!z.Write(z.Id is 4028 or 4048 ? target.Grip : target.Base))
                        { report=$"RGB write failed ({z.Id}). Disable and retry."; return; }
                    }
                    last=target;
                    Thread.Sleep(90);
                }
                wake.WaitOne(100);
            }
        }
        catch(DllNotFoundException) { report="RGB requires MOZA_SDK.dll (x64). See README. DirectInput remains available."; }
        catch(Exception ex) { report="Lighting unavailable: "+ex.GetType().Name; }
        finally
        {
            foreach(var z in zones) if(!z.Write(null)) report="Restore failed. Reapply your Cockpit lighting preset.";
            foreach(var h in handles) Moza_DeviceClose(h);
            if(initialized) Moza_Shutdown();
        }
    }
    public void Dispose() { closing=true; wake.Set(); worker.Join(); wake.Dispose(); }
}
