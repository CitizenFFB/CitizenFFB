using SharpDX.DirectInput;
using System.Text.RegularExpressions;

static class Controllers
{
    public static DeviceInstance[] List(DirectInput di)
    {
        var attached=DeviceEnumerationFlags.AttachedOnly;
        return di.GetDevices(DeviceClass.GameControl,attached)
            .Concat(di.GetDevices(DeviceClass.All,attached|DeviceEnumerationFlags.ForceFeedback))
            .DistinctBy(d=>d.InstanceGuid).ToArray();
    }

    public static bool Matches(string product,string instance) =>
        Regex.IsMatch(product+" "+instance,@"(?i)(?<![a-z0-9])(?:moza[ _-]*)?ab[ _-]*6(?![0-9])");

    public static bool Matches(DeviceInstance d)=>Matches(d.ProductName,d.InstanceName);
    public record Port(Guid Id,bool Ffb,int Axes,string Info);
    public static Port Probe(DirectInput di,DeviceInstance d)
    {
        try
        {
            using var joystick=new Joystick(di,d.InstanceGuid);
            var caps=joystick.Capabilities;
            bool ffb=caps.Flags.HasFlag(DeviceFlags.ForceFeedback);
            return new(d.InstanceGuid,ffb,caps.AxeCount,
                $"FFB: {ffb} · axes: {caps.AxeCount} · buttons: {caps.ButtonCount}");
        }
        catch(SharpDX.SharpDXException ex) { return new(d.InstanceGuid,false,0,ex.Message); }
    }
    public static Port Choose(Port[] ports,Guid? preferred)
    {
        var usable=ports.Where(p=>p.Ffb && p.Axes>=2).ToArray();
        if(preferred.HasValue) return usable.FirstOrDefault(p=>p.Id==preferred);
        return usable.Length==1?usable[0]:null;
    }
    public static string Describe(DeviceInstance d)=>
        $"{d.ProductName} · {d.InstanceName} · {d.Type} · {d.ProductGuid.ToString()[..8]}";
}
