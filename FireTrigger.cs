using SharpDX.DirectInput;

record FireTrigger(Guid Device,string Name,int Button)
{
    public string Description=>$"{Name} · {Device.ToString()[..8]} · Button {Button+1}";

    public static Joystick Open(DirectInput di,Guid id,IntPtr window)
    {
        var js=new Joystick(di,id);
        try
        {
            js.SetCooperativeLevel(window,CooperativeLevel.Background|CooperativeLevel.NonExclusive);
            js.Acquire();
            return js;
        }
        catch { js.Dispose(); throw; }
    }

    public static int Rising(bool[] before,bool[] after)
    {
        for(int i=0;i<Math.Min(before.Length,after.Length);i++)
            if(after[i] && !before[i]) return i;
        return -1;
    }

    public static FireTrigger Learn(Form owner)
    {
        using var dialog=new Form {Text="Learn gunfire trigger",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(540,140),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false};
        var prompt=new Label {Left=18,Top=16,Width=505,Height=72};
        var cancel=new System.Windows.Forms.Button {Text="Cancel",DialogResult=DialogResult.Cancel,Left=395,Top=90,Width=120,Height=32};
        dialog.CancelButton=cancel;
        dialog.Controls.AddRange([prompt,cancel]);
        using var di=new DirectInput();
        using var timer=new System.Windows.Forms.Timer {Interval=20};
        var devices=new List<(DeviceInstance Device,Joystick Stick,bool[] Before)>();
        FireTrigger result=null;
        try
        {
            foreach(var d in Controllers.List(di).OrderByDescending(d=>Controllers.Matches(d)))
            {
                Joystick js=null;
                try
                {
                    js=Open(di,d.InstanceGuid,dialog.Handle);
                    js.Poll();
                    devices.Add((d,js,js.GetCurrentState().Buttons));
                }
                catch(SharpDX.SharpDXException) { js?.Dispose(); }
            }
            if(devices.Count==0) throw new Exception("No readable controllers. Check Devices.");
            prompt.Text=$"Listening on {devices.Count} controllers. Release the trigger, then press it once. No motor effects will play.";
            timer.Tick+=(_,_)=>{
                for(int i=0;i<devices.Count;i++)
                {
                    var (d,js,before)=devices[i];
                    try
                    {
                        js.Poll();
                        var state=js.GetCurrentState().Buttons;
                        int index=Rising(before,state);
                        devices[i]=(d,js,state);
                        if(index<0) continue;
                        result=new(d.InstanceGuid,d.ProductName,index);
                        dialog.DialogResult=DialogResult.OK;
                        return;
                    }
                    catch(SharpDX.SharpDXException) { js.Dispose(); devices.RemoveAt(i--); }
                }
                if(devices.Count==0) prompt.Text="Controllers disconnected. Cancel and retry.";
            };
            timer.Start();
            dialog.ShowDialog(owner);
            return result;
        }
        finally { timer.Stop(); foreach(var entry in devices) entry.Stick.Dispose(); }
    }
}

sealed class Recoil
{
    public static bool InNav(Flight.Ship ship)=>ship?.MasterMode?.Mode==1;
    public static string Mode(Flight.Ship ship)=>ship?.MasterMode?.Mode switch
    {
        1=>"NAV",2=>"SCM",3=>"Stealth",_=>""
    };
    long until;
    int level;
    string key="";
    public string Source {get;private set;}="Idle";
    public int Read(Flight.Ship ship,int game,bool pressed,long now)
    {
        if(InNav(ship))
        {
            until=0;
            level=0;
            Source="Blocked in NAV";
            return 0;
        }
        var next=FlightEffects.Key(ship);
        bool dead=ship is {HasHealth:true,Health:0};
        if(next!=key || dead || ship?.Type!=1) until=0;
        key=next;
        if(!dead && game>0)
        {
            level=game;
            Source="Star Citizen";
            until=now+160;
        }
        else if(!dead && ship?.Type==1 && pressed && (now>=until || Source!="Star Citizen"))
        {
            level=10000;
            Source="Trigger";
            until=now+160;
        }
        if(now<until) return level;
        Source="Idle";
        return 0;
    }
}
