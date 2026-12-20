using Flight;
using Grpc.Core;
using Grpc.Net.Client;
using SharpDX.DirectInput;
using System.Text.Json;
using Levels = Program.Levels;
using Button = System.Windows.Forms.Button;

sealed class Dashboard : Form
{
    static readonly string[] names = ["Horizontal resistance","Pitch resistance","Horizontal damping","Pitch damping","Gunfire","Stick shaker",
        "Boost","Air stiffness","High G","Engine resistance","Gear lock","VTOL lock",
        "Hull loss","Shield loss","Touchdown","Quantum spool","Quantum entry / exit","Zero health"];
    static readonly string[] hints = ["Move left and right","Move forward and back","Sweep sideways quickly","Sweep fore and aft quickly","Vertical buzz · 25 Hz","Sideways rumble · 12.5 Hz",
        "Sideways rumble","Move away from center","Move against friction","Move as friction fades","Vertical click","Sideways click",
        "Sideways impact","Short vertical buzz","Vertical thump","Rising rumble","Vertical kick","Decaying rumble"];
    readonly StrengthBar[] gains = new StrengthBar[FlightEffects.Count];
    readonly StrengthBar[] meters = new StrengthBar[FlightEffects.Count];
    readonly List<Button> actions = new();
    readonly Label status = new(), device = new(), telemetry = new();
    readonly System.Windows.Forms.Timer health = new() {Interval=1000};
    static void Badge(Label label,string text,Color color)
    {
        label.Text=text;
        label.ForeColor=color==Color.Firebrick?Color.Salmon:color==teal?Color.Aquamarine:
            color==Color.DarkGoldenrod?Color.Gold:Color.Gainsboro;
        label.BackColor=Color.FromArgb(30,51,70);
        label.TextAlign=ContentAlignment.MiddleCenter;
    }
    readonly TextBox password = new() { UseSystemPasswordChar = true, PlaceholderText = "Game telemetry passphrase", MaxLength = 128 };
    readonly CheckBox yaw = new() { Text = "Use yaw instead of roll" };
    readonly System.Windows.Forms.Timer timer = new() { Interval = 15 };
    readonly string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CitizenFFB","settings.json");
    Guid? preferred;
    DebugLog log;
    long nextSample;
    string lastEvent,lastDevice;
    int skipped,repeats;
    void OpenLogs()
    {
        try
        {
            if(log.Error!=null) { status.Text="Logging unavailable · "+log.Error; return; }
            Directory.CreateDirectory(log.Folder);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(log.Folder) {UseShellExecute=true});
        }
        catch(Exception) { status.Text="Logs folder: "+log.Folder; }
    }
    record Settings(int[] Gains, bool Yaw, int[] Profile=null, Dictionary<string,int> Ships=null, Guid? Preferred=null,
        Dictionary<string,LightSetting> Lighting=null,int Master=100,FireTrigger Trigger=null,int[] NavGains=null);
    readonly ComboBox mix=new(){DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Effect profile"};
    int[][] banks;
    int editing;
    void SwitchMix(int index)
    {
        if(index==editing || index<0) return;
        banks[editing]=Strengths();
        editing=index;
        for(int i=0;i<gains.Length;i++) gains[i].Value=banks[index][i];
        undoGains=null;
        undo.Enabled=false;
        bulkNote.Text=index==1?"Editing NAV · live gunfire is blocked":"Editing SCM · also used outside NAV";
    }
    readonly StrengthBar master=new(){Maximum=150,Value=100,AccessibleName="Master strength"};
    readonly Label triggerInfo=new();
    FireTrigger trigger;
    Joystick triggerStick;
    Recoil recoil=new();
    long pressedUntil;
    bool triggerMissing;
    void Bind(FireTrigger value)
    {
        trigger=value;
        triggerInfo.Text=value?.Description??"Game telemetry only · no trigger assigned";
    }
    void OpenTrigger()
    {
        triggerMissing=false;
        pressedUntil=0;
        if(trigger==null) return;
        input??=new DirectInput();
        try
        {
            triggerStick=stick!=null && stick.Information.InstanceGuid==trigger.Device
                ?stick:FireTrigger.Open(input,trigger.Device,Handle);
        }
        catch(SharpDX.SharpDXException) { triggerMissing=true; }
    }
    void PollTrigger(long now)
    {
        if(triggerStick==null || triggerMissing) return;
        try
        {
            triggerStick.Poll();
            var buttons=triggerStick.GetCurrentState().Buttons;
            if((uint)trigger.Button>=buttons.Length) triggerMissing=true;
            else if(buttons[trigger.Button]) pressedUntil=now+75;
        }
        catch(SharpDX.SharpDXException) { triggerMissing=true; pressedUntil=0; }
    }
    readonly Dictionary<string,int> classes=new(StringComparer.OrdinalIgnoreCase);
    readonly ComboBox size=new() {DropDownStyle=ComboBoxStyle.DropDownList};
    readonly NumericUpDown[] profile=new NumericUpDown[7];
    readonly NumericUpDown preview=new() {DecimalPlaces=3,Maximum=100,Increment=.05m};
    readonly Label identity=new();
    string shipKey="";
    FlightEffects effects=new();
    Control host;
    double factor=1;
    void SetShip(string key)
    {
        if(key==shipKey) return;
        shipKey=key;
        int? auto=ShipCatalog.Find(key);
        bool custom=classes.TryGetValue(key,out int selected);
        identity.Text=key==""?"No ship · select a size to preview offline":
            (custom?"Saved":auto.HasValue?"Automatic":"Unknown")+" · "+key;
        size.SelectedIndex=custom?selected:auto??1;
    }
    double Multiplier(double density)
    {
        double N(int i)=>(double)profile[i].Value;
        return FlightEffects.Factor(density,N(2),N(0),N(1),N(3+size.SelectedIndex));
    }
    DirectInput input;
    Joystick stick;
    Output output;
    GrpcChannel channel;
    AsyncServerStreamingCall<Frame> call;
    Task<bool> pending;
    long deadline;
    long retryAt;
    int attempts;
    readonly Label vibration=new(){AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft};
    readonly CheckBox mute=new(){Text="Mute vibration"};
    readonly NumericUpDown batch=new(){Minimum=5,Maximum=25,Value=5};
    int[] undoGains;
    Button undo,apply;
    readonly Label bulkNote=new(){TextAlign=ContentAlignment.MiddleLeft};
    static readonly int[] vibrationRows=[4,5,6,10,11,12,13,14,15,16,17];
    ulong? sequence;
    int test = -1;
    static readonly Color teal = Color.FromArgb(0,107,104);
    static readonly Color surface=Color.FromArgb(24,37,54),accent=Color.FromArgb(86,226,206),button=Color.FromArgb(44,65,87);

    T Place<T>(T c,int x,int y,int w,int h) where T:Control
    {
        c.SetBounds(x,y,w,h);
        if(c is TextBox or NumericUpDown or ComboBox)
        {
            c.BackColor=button;
            c.ForeColor=Color.White;
            if(c is ComboBox box) box.FlatStyle=FlatStyle.Flat;
        }
        (host??this).Controls.Add(c);
        return c;
    }
    Label Caption(string text,int x,int y,int w) => Place(new Label {Text=text,TextAlign=ContentAlignment.MiddleLeft},x,y,w,30);
    Button ActionButton(string text,int x,int y,int w,Action action,Color color,bool idle=true)
    {
        var b = Place(new Button {Text=text,FlatStyle=FlatStyle.Flat,BackColor=color==ForeColor?button:color,ForeColor=Color.White},x,y,w,34);
        b.FlatAppearance.BorderSize=0;
        b.Click += (_,_) => Guard(action);
        if(idle) actions.Add(b);
        return b;
    }

    public Dashboard()
    {
        Text=Program.Title+"  /  MOZA AB6";
        Font=new Font("Segoe UI",10);
        BackColor=Color.FromArgb(12,22,35);
        ForeColor=Color.FromArgb(232,241,250);
        AutoScaleDimensions=new SizeF(96,96);
        AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(864,692);
        DoubleBuffered=true;
        AutoScroll=true;
        FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        SuspendLayout();
        host=Place(new Panel {BackColor=Color.FromArgb(6,23,42)},0,0,864,64);
        using(var stream=typeof(Dashboard).Assembly.GetManifestResourceStream("citizenffb.png"))
        using(var logo=Image.FromStream(stream))
        {
            var icon=Place(new PictureBox {Image=new Bitmap(logo,80,80),SizeMode=PictureBoxSizeMode.Zoom},16,12,40,40);
            icon.Disposed+=(_,_)=>icon.Image?.Dispose();
        }
        var brand=Caption("CitizenFFB",64,16,130);
        brand.Font=new Font(Font.FontFamily,15,FontStyle.Bold);
        brand.ForeColor=Color.White;
        Place(telemetry,204,14,189,36);
        Place(device,403,14,232,36);
        Badge(telemetry,"SC · Idle",ForeColor);
        Badge(device,"AB6 · Checking",ForeColor);
        ActionButton("Devices",646,15,94,ShowDevices,ForeColor);
        var logs=ActionButton("Open logs",748,15,98,OpenLogs,ForeColor,false);
        host=null;
        host=Place(new Panel {BackColor=surface},0,64,864,77);
        Caption("Effect profile",246,4,138).ForeColor=accent;
        mix.Items.AddRange(["SCM","NAV"]);
        mix.SelectedIndex=0;
        Place(mix,246,36,120,30);
        mix.SelectedIndexChanged+=(_,_)=>SwitchMix(mix.SelectedIndex);
        Caption("Master strength",20,4,183).Font=new Font(Font,FontStyle.Bold);
        Place(master,16,34,159,32);
        var masterText=Caption("100%",177,35,62);
        masterText.ForeColor=accent;
        master.ValueChanged+=(_,_)=>masterText.Text=master.Value+"%";
        Place(new Panel {BackColor=BackColor},388,12,2,53);
        Place(batch,411,15,69,29);
        batch.AccessibleName="Strength for all effects, 5 to 25 percent";
        apply=ActionButton("Apply 5% to all effects",492,10,246,ApplyAll,teal,false);
        batch.ValueChanged+=(_,_)=>apply.Text=$"Apply {batch.Value}% to all effects";
        undo=ActionButton("Undo",748,10,98,UndoAll,ForeColor,false);
        undo.EnabledChanged+=(_,_)=>undo.Visible=undo.Enabled;
        undo.Enabled=false;
        Place(bulkNote,411,43,440,29);
        bulkNote.ForeColor=accent;
        bulkNote.Text="5–25% for this profile, including muted effects";
        host=null;
        string[] titles=["Stick & recoil","Flight systems","Damage & travel","Ship profiles","Lighting","Advanced"];
        var pages=new Panel[titles.Length];
        var nav=new Button[titles.Length];
        void SelectPage(int selected)
        {
            for(int i=0;i<nav.Length;i++)
            {
                pages[i].Visible=i==selected;
                nav[i].BackColor=i==selected?teal:BackColor;
                nav[i].ForeColor=i==selected?Color.White:ForeColor;
            }
        }
        for(int i=0;i<titles.Length;i++)
        {
            int n=i;
            nav[i]=ActionButton(titles[i],16+139*i,152,137,()=>SelectPage(n),teal,false);
            nav[i].UseMnemonic=false;
            pages[i]=Place(new Panel {BackColor=surface},16,186,832,332);
        }
        SelectPage(0);
        for(int page=0;page<3;page++)
        {
        host=pages[page];
        Caption("Effect",20,3,200).ForeColor=accent;
        Caption("Strength",268,3,170).ForeColor=accent;
        Caption("Signal",605,3,85).ForeColor=accent;
        for(int i=page*6;i<page*6+6;i++)
        {
            int n=i, y=33+(i%6)*49;
            Place(new Panel {BackColor=BackColor},20,y,792,1);
            var title=Caption(names[i],20,y+2,236);
            title.Height=24;
            title.Font=new Font(Font,FontStyle.Bold);
            var hint=Caption(hints[i],20,y+24,242);
            hint.Height=20;
            hint.ForeColor=Color.FromArgb(167,188,209);
            hint.Font=new Font(Font.FontFamily,9);
            var value=Caption(i<6?"5%":"3%",526,y+9,57);
            var slider=gains[i]=Place(new StrengthBar {Value=i<6?5:3,AccessibleName=names[i]},261,y+8,257,32);
            slider.ValueChanged+=(_,_)=>value.Text=slider.Value+"%";
            meters[i]=Place(new StrengthBar(true) {Maximum=10000,AccessibleName=names[i]+" signal"},605,y+20,96,8);
            ActionButton("Test",733,y+7,79,()=>Begin(n,true),ForeColor);
        }
        }
        host=pages[3];
        Place(identity,24,18,470,30);
        identity.Text="No ship · select a size to preview offline";
        size.Items.AddRange(["Small","Medium","Large","Capital"]);
        size.SelectedIndex=1;
        Place(size,516,14,232,32);
        size.SelectionChangeCommitted+=(_,_)=>{
            if(shipKey!="") { classes[shipKey]=size.SelectedIndex; identity.Text="Custom · "+shipKey; }
        };
        Caption("Size is automatic. Choose a different size and save to override it. Unknown ships use Medium.",24,49,770);
        string[] labels=["Space strength %","Full atmosphere %","Full density (kg/m³)","Small %","Medium %","Large %","Capital %"];
        int[] defaults=[90,110,1225,85,100,115,125];
        for(int i=0;i<7;i++)
        {
            int x=i<3?24:430,y=90+(i<3?i:i-3)*42;
            Caption(labels[i],x,y,190);
            bool d=i==2;
            profile[i]=Place(new NumericUpDown {DecimalPlaces=d?3:0,Minimum=d?.001m:0,Maximum=d?100:150,
                Increment=d?.05m:5,Value=defaults[i]/(d?1000m:1)},x+195,y,116,30);
        }
        Caption("Offline test density",24,216,190);
        Place(preview,219,216,116,30);
        Caption("Strength blends from space to full atmosphere as density rises, then scales by ship size.",24,260,770);
        Caption("Offline density (kg/m³) and size affect Test buttons. Each output axis per effect type caps at 25%.",24,291,790);
        host=pages[4];
        BuildLights();
        host=pages[5];
        Caption("Optional fire button fallback",24,15,740).Font=new Font(Font,FontStyle.Bold);
        Caption("Star Citizen takes priority. Learn your fire button to fill in missing gunfire telemetry.",24,53,760);
        Place(triggerInfo,24,100,760,36);
        Bind(null);
        ActionButton("Learn trigger",24,148,165,()=>{
            var selected=FireTrigger.Learn(this);
            if(selected!=null) Bind(selected);
        },teal);
        ActionButton("Clear binding",204,148,165,()=>Bind(null),ForeColor);
        Caption("Save settings to keep this choice. Use Monitor to check the source without motor output.",24,196,770);
        Caption("NAV blocks both gunfire sources. In other modes a trigger press can simulate dry fire.",24,232,770);
        Caption("For LEDs, enable RGB in Lighting and check Gunfire. Global strength affects motors only.",24,268,770);
        host=null;
        Place(yaw,21,525,212,34);
        ActionButton("Import…",457,525,114,()=>Preset(false),button);
        ActionButton("Export…",580,525,114,()=>Preset(true),button);
        ActionButton("Save settings",703,525,145,Save,ForeColor,false);
        Place(password,20,578,294,32);
        ActionButton("Monitor",328,573,121,()=>Begin(-1,false),ForeColor);
        ActionButton("Start live FFB",460,573,204,()=>Begin(-1,true),teal);
        ActionButton("Stop   ·   F12",676,573,172,()=>Stop("Stopped."),Color.Firebrick,false);
        Place(vibration,21,611,820,28);
        vibration.Text="Vibration · Idle";
        vibration.ForeColor=accent;
        Place(mute,253,525,170,34);
        Place(status,21,641,820,49);
        status.Text="Hold the grip and start low. Test runs for two seconds without the game.";
        ResumeLayout(true);
        timer.Tick+=(_,_)=>Guard(Tick);
        FormClosing+=(_,_)=>Stop("Closing");
        FormClosed+=(_,_)=>{ lights?.Dispose(); ledTimer.Dispose(); health.Dispose(); timer.Dispose(); log?.Dispose(); };
        Deactivate+=(_,_)=>{ if(test>=0) Stop("Test stopped when window lost focus."); };
        health.Tick+=(_,_)=>{
            Guard(RefreshDevice);
            if(device.Text!=lastDevice) log.Add("Device "+(lastDevice=device.Text));
            if(log.Error!=null) logs.Text="Log error";
        };
        Shown+=(_,_)=>{
            log=new DebugLog(Path.Combine(Path.GetDirectoryName(path),"Logs"));
            Guard(RefreshDevice); health.Start();
        };
        banks=[Strengths(),Strengths()];
        try
        {
            if(File.Exists(path)) Restore(JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)),false);
        }
        catch(Exception) { status.Text="Could not load settings. Using defaults."; }
    }
    void Restore(Settings s,bool portable)
    {
                if(s?.Gains is not {Length:>=6} || (portable && (s.Gains.Length!=gains.Length ||
                    s.Gains.Any(v=>v<0 || v>25) || s.Master is <0 or >150 || s.Profile?.Length!=7 ||
                    s.Profile.Where((v,i)=>i==2?v<1 || v>100000:v<0 || v>150).Any() ||
                    s.Ships?.Values.Any(v=>v<0 || v>3)==true)) ||
                    (s.NavGains!=null && (s.NavGains.Length!=gains.Length || s.NavGains.Any(v=>v<0 || v>25))))
                    throw new InvalidDataException("Invalid CitizenFFB preset.");
                yaw.Checked=s.Yaw;
                if(!portable) { preferred=s.Preferred; Bind(s.Trigger); }
                master.Value=Math.Clamp(s.Master,0,150);
                LoadColors(s.Lighting);
                var standard=Strengths();
                for(int i=0;i<Math.Min(gains.Length,s.Gains.Length);i++) standard[i]=Math.Clamp(s.Gains[i],0,25);
                banks=[standard,(s.NavGains??standard).ToArray()];
                for(int i=0;i<gains.Length;i++) gains[i].Value=banks[editing][i];
                undoGains=null;
                undo.Enabled=false;
                if(s.Profile?.Length==7)
                    for(int i=0;i<7;i++) profile[i].Value=Math.Clamp(s.Profile[i]/(i==2?1000m:1),profile[i].Minimum,profile[i].Maximum);
                classes.Clear();
                if(s.Ships!=null) foreach(var pair in s.Ships) classes[pair.Key]=Math.Clamp(pair.Value,0,3);
    }
    string SerializeSettings(bool portable)
    {
        banks[editing]=Strengths();
        return JsonSerializer.Serialize(new Settings(banks[0],yaw.Checked,
            profile.Select((p,i)=>(int)(p.Value*(i==2?1000:1))).ToArray(),classes,
            portable?null:preferred,ColorsToSave(),master.Value,portable?null:trigger,banks[1]),
            new JsonSerializerOptions {WriteIndented=true,DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull});
    }
    void Preset(bool export)
    {
        using FileDialog dialog=export?new SaveFileDialog {FileName="CitizenFFB.json"}:new OpenFileDialog();
        dialog.Filter="CitizenFFB preset (*.json)|*.json";
        if(dialog.ShowDialog(this)!=DialogResult.OK) return;
        try
        {
            if(export) File.WriteAllText(dialog.FileName,SerializeSettings(true));
            else
            {
                if(new FileInfo(dialog.FileName).Length>1048576) throw new InvalidDataException("Preset exceeds 1 MB.");
                Restore(JsonSerializer.Deserialize<Settings>(File.ReadAllText(dialog.FileName)),true);
                bulkNote.Text="Both profiles loaded. Save settings to keep.";
            }
            status.Text=(export?"Exported ":"Imported ")+Path.GetFileName(dialog.FileName);
        }
        catch(Exception ex) { status.Text="Preset error · "+ex.Message; }
    }

    void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path,SerializeSettings(false));
        bulkNote.Text="Strengths saved. Applying a new value includes muted effects.";
        if(!timer.Enabled) status.Text="Effects, profiles and lighting saved. Passphrase excluded.";
    }
    int[] Strengths()=>gains.Select(g=>g.Value).ToArray();
    void ApplyAll()
    {
        int[] values=Strengths();
        int count=values.Count(v=>v!=(int)batch.Value);
        if(count==0) { bulkNote.Text=$"All effects are already at {batch.Value}%."; return; }
        undoGains=values;
        foreach(var gain in gains) gain.Value=(int)batch.Value;
        undo.Enabled=true;
        bulkNote.Text=$"Updated {count} of {gains.Length} effects to {batch.Value}%. Save to keep.";
    }
    void UndoAll()
    {
        if(undoGains==null) return;
        for(int i=0;i<gains.Length;i++) gains[i].Value=undoGains[i];
        undoGains=null;
        undo.Enabled=false;
        bulkNote.Text="Previous strengths restored. Save to keep.";
    }
    void Guard(Action action)
    {
        try { action(); }
        catch(Exception ex)
        {
            bool hardware=ex is SharpDX.SharpDXException;
            string code=ex is RpcException fault ? fault.StatusCode.ToString() : $"0x{ex.HResult:X8}";
            Stop("Stopped · "+ex.Message,$"Error {ex.GetType().Name} {code}");
            if(hardware) Badge(device,"AB6 · DirectInput error",Color.Firebrick);
            if(ex is RpcException rpc) Badge(telemetry,rpc.StatusCode==StatusCode.Unauthenticated?
                "SC · Check passphrase":"SC · Connection lost",Color.Firebrick);
        }
    }
    void ShowDevices()
    {
        using var di=new DirectInput();
        var devices=Controllers.List(di);
        var ports=devices.Select(d=>Controllers.Probe(di,d)).ToArray();
        string report=devices.Length==0
            ? "Windows DirectInput returned no controllers. Check joy.cpl on this PC, USB data connection and controller hiding software."
            : string.Join("\r\n\r\n",devices.Select((d,i)=>$"{d.ProductName} · {ports[i].Id}\r\n{ports[i].Info}"));
        using var dialog=new Form { Text="Choose AB6 force feedback output",ClientSize=new Size(640,380),
            StartPosition=FormStartPosition.CenterParent,Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false };
        var choices=new ComboBox {Left=16,Top=16,Width=608,DropDownStyle=ComboBoxStyle.DropDownList};
        var ids=new List<Guid?> {null};
        choices.Items.Add("Automatic · use the only AB6 with FFB and at least two axes");
        for(int i=0;i<devices.Length;i++)
        {
            var p=ports[i];
            if(!Controllers.Matches(devices[i]) || !p.Ffb || p.Axes<2) continue;
            choices.Items.Add($"AB6 · {p.Id.ToString()[..8]} · {p.Info}");
            ids.Add(p.Id);
        }
        choices.SelectedIndex=Math.Max(0,ids.IndexOf(preferred));
        var apply=new Button {Text="Use device",Left=490,Top=330,Width=134,Height=36,DialogResult=DialogResult.OK};
        dialog.Controls.AddRange([choices,new Label {Left=16,Top=56,Width=608,Height=40,
            Text="Choose by instance ID. Use Save settings in the main window to remember your choice."},
            new TextBox {Left=16,Top=98,Width=608,Height=220,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Text=report},apply]);
        if(dialog.ShowDialog(this)==DialogResult.OK) { preferred=ids[choices.SelectedIndex]; RefreshDevice(); }
    }
    DeviceInstance FindBase(DirectInput di)
    {
        var devices=Controllers.List(di);
        var ports=devices.Where(Controllers.Matches).Select(d=>Controllers.Probe(di,d)).ToArray();
        var port=Controllers.Choose(ports,preferred);
        if(port==null)
        {
            Badge(device,devices.Length==0?"No DirectInput controllers":
                ports.Length==0?"AB6 not found · See Devices":
                preferred.HasValue?"AB6 · Reselect in Devices":
                ports.Any(p=>p.Ffb && p.Axes>=2)?"AB6 · Choose in Devices":"AB6 · Check FFB in Devices",Color.Firebrick);
            return null;
        }
        Badge(device,"AB6 · Connected · "+port.Id.ToString()[..8],teal);
        return devices.Single(d=>d.InstanceGuid==port.Id);
    }
    void RefreshDevice()
    {
        if(stick!=null)
        {
            stick.Poll();
            stick.GetCurrentState();
            Badge(device,"AB6 · Input acquired",teal);
            return;
        }
        using var di=new DirectInput();
        FindBase(di);
    }

    static bool Retryable(StatusCode code)=>code is StatusCode.Unavailable or StatusCode.Cancelled
        or StatusCode.DeadlineExceeded or StatusCode.Internal or StatusCode.Unknown or StatusCode.Aborted;
    void CloseStream()
    {
        call?.Dispose(); call=null;
        channel?.Dispose(); channel=null;
        pending=null;
        sequence=null;
    }
    void Connect()
    {
        retryAt=0;
        deadline=Environment.TickCount64+8000;
        channel=GrpcChannel.ForAddress("http://127.0.0.1:2942",new GrpcChannelOptions { HttpHandler=new SocketsHttpHandler {UseProxy=false} });
        call=new GameTelemetryService.GameTelemetryServiceClient(channel).TelemetryStream(new Request(),
            new Metadata { {"authorization","Bearer "+password.Text} });
        pending=call.ResponseStream.MoveNext(CancellationToken.None);
        status.Text=attempts==0?"Connecting to Star Citizen…":"Reconnecting to Star Citizen…  F12 cancels.";
        Badge(telemetry,"SC · Connecting",Color.DarkGoldenrod);
    }
    void Retry(string reason,long now)
    {
        output?.Apply(default);
        ClearLights();
        foreach(var meter in meters) meter.Value=0;
        vibration.Text="Vibration · Paused";
        CloseStream();
        effects=new();
        recoil=new();
        pressedUntil=0;
        SetShip("");
        attempts=Math.Min(5,attempts+1);
        int seconds=Math.Min(15,1<<(attempts-1));
        retryAt=now+seconds*1000;
        log?.Add($"SC {reason}. Retry in {seconds}s");
        Badge(telemetry,"SC · Reconnecting",Color.DarkGoldenrod);
        status.Text=$"{reason}. Output paused. Retrying in {seconds}s. Stop or F12 cancels automatic resume.";
    }
    void Begin(int row,bool motors)
    {
        if(timer.Enabled) return;
        nextSample=0;
        lastEvent=null;
        skipped=repeats=0;
        log?.Add($"Begin mode={(row>=0?names[row]:motors?"Live FFB":"Monitor")} master={master.Value}% gains={string.Join(",",Strengths())} yaw={yaw.Checked} triggerButton={trigger?.Button+1} RGB={lights!=null}");
        if(row<0 && string.IsNullOrWhiteSpace(password.Text)) throw new Exception("Enter the Game Telemetry passphrase.");
        if(row>=0 && gains[row].Value==0) throw new Exception("Raise this effect above 0% to test.");
        if(motors)
        {
            input=new DirectInput();
            var d=FindBase(input) ?? throw new Exception(device.Text);
            log?.Add("AB6 selected "+d.InstanceGuid.ToString()[..8]);
            stick=new Joystick(input,d.InstanceGuid);
            stick.SetCooperativeLevel(Handle,CooperativeLevel.Background|CooperativeLevel.Exclusive);
            stick.Acquire();
            output=new Output(stick);
            output.Initialize(row<0 ? -1 : FlightEffects.Slots[row]);
            RefreshDevice();
        }
        if(row<0)
        {
            recoil=new();
            OpenTrigger();
            Connect();
        }
        effects=new();
        ClearLights();
        test=row;
        deadline=Environment.TickCount64+(row<0?8000:2000);
        foreach(var b in actions) b.Enabled=false;
        mix.Enabled=password.Enabled=yaw.Enabled=false;
        timer.Interval=row<0?15:40;
        timer.Start();
    }

    void Tick()
    {
        long now=Environment.TickCount64;
        if((Program.GetAsyncKeyState(0x7B)&0x8000)!=0) { Stop("Stopped by F12."); return; }
        Advance(now);
    }
    void Advance(long now)
    {
        if(retryAt!=0)
        {
            if(now>=retryAt) Connect();
            return;
        }
        if(now>=deadline) {
            if(test>=0) Stop($"{names[test]} finished. Last driver sample\n{output.Report}");
            else Retry("Telemetry timed out",now);
            return;
        }
        int[] raw;
        float? nativeGun=null;
        string source="Test";
        string mode="";
        bool traveling=false;
        if(test>=0)
        {
            raw=FlightEffects.Sample(test,2000-(deadline-now));
            factor=Multiplier((double)preview.Value);
            status.Text=$"Testing {names[test]} · {hints[test]} · {(deadline-now)/1000.0:F1} s";
        }
        else
        {
            PollTrigger(now);
            if(!pending.IsCompleted) return;
            try
            {
                if(!pending.GetAwaiter().GetResult()) { Retry("Stream ended",now); return; }
            }
            catch(RpcException ex) when(Retryable(ex.StatusCode)) { Retry(ex.StatusCode.ToString(),now); return; }
            catch(OperationCanceledException) { Retry("Stream interrupted",now); return; }
            var frame=call.ResponseStream.Current;
            pending=call.ResponseStream.MoveNext(CancellationToken.None);
            if(frame.Header==null || frame.Header.Sequence<=sequence) { repeats++; return; }
            if(sequence is ulong prev) skipped+=(int)Math.Min(1000000UL,frame.Header.Sequence-prev-1);
            else
            {
                Badge(telemetry,"SC · Receiving",teal);
                attempts=0;
                log?.Add("SC receiving");
            }
            sequence=frame.Header.Sequence;
            deadline=now+300;
            var ship=frame.Vehicle?.State;
            mode=Recoil.Mode(ship);
            mix.SelectedIndex=Recoil.InNav(ship)?1:0;
            if(Recoil.InNav(ship)) pressedUntil=0;
            traveling=ship?.QuantumTravel?.State==4;
            SetShip(FlightEffects.Key(ship));
            double density=FlightEffects.Density(ship);
            factor=Multiplier(density);
            raw=effects.Read(frame,yaw.Checked,now);
            nativeGun=frame.ForceFeedback?.Gunfire;
            raw[4]=recoil.Read(ship,raw[4],now<pressedUntil,now);
            source=recoil.Source;
            if(ship?.Type!=1) pressedUntil=0;
            status.Text=(output==null?"Monitoring":"Live FFB")+$" · {ship?.Name}"+(mode==""?"":" · "+mode)+$" · {size.Text} · {density:F3} kg/m³";
        }
        factor*=master.Value/100.0;
        if(lights!=null)
        {
            UpdateLights(raw,now,traveling,mode=="NAV");
        }
        status.Text+=$" · {factor:P0} strength";
        if(test<0) status.Text+=$"\nGunfire: {recoil.Source} · "+
            (triggerMissing?"Trigger unavailable":trigger==null?"Trigger not bound":"Trigger bound")+
            " · RGB: "+(lights==null?"Off":current<0?"Idle":palette[current].Name);
        var strengths=Strengths();
        var levels=FlightEffects.Mix(raw,strengths,factor,effects.SideShield);
        string sources=string.Join(", ",vibrationRows.Where(i=>Math.Round(raw[i]*strengths[i]*factor/100)>0).Select(i=>names[i]));
        if(mute.Checked) levels=levels with {Gun=0,Shake=0};
        string label=(mute.Checked?"Muted":output==null?"Preview":"Vibration")+" · "+(sources.Length==0?"None":sources);
        if(vibration.Text!=label) vibration.Text=label;
        output?.Apply(levels);
        string key=$"ship={shipKey} source={source} trigger={(triggerMissing?"unavailable":trigger==null?"unbound":now<pressedUntil?"pressed":"released")} native={(nativeGun==null?"missing":nativeGun>0?"active":"zero")} RGB={(lights==null?"off":current<0?"idle":palette[current].Name)}";
        key+=" mode="+mode+" "+label;
        if(now>=nextSample || key!=lastEvent)
        {
            lastEvent=key;
            nextSample=now+1000;
            log?.Add($"{key} nativeGun={nativeGun} gunInput={raw[4]} gunGain={gains[4].Value}% master={master.Value}% scale={factor:F3} requested={(output==null?"monitor only":levels.ToString())} gaps={skipped} duplicates={repeats}"+(test>=0?" "+output.Report:""));
        }
        if(test>=0) status.Text+="\n"+output.Report;
        for(int i=0;i<meters.Length;i++) meters[i].Value=raw[i];
    }

    void Stop(string message,string diagnostic=null)
    {
        log?.Add($"Stop {diagnostic??message} gaps={skipped} duplicates={repeats}");
        ClearLights();
        timer.Stop();
        Badge(telemetry,"SC · Idle",ForeColor);
        if(stick!=null) Badge(device,"AB6 · Checking",ForeColor);
        test=-1;
        retryAt=0;
        attempts=0;
        vibration.Text="Vibration · Idle";
        output?.Dispose(); output=null;
        if(triggerStick!=stick) triggerStick?.Dispose();
        triggerStick=null;
        stick?.Dispose(); stick=null;
        input?.Dispose(); input=null;
        CloseStream();
        SetShip("");
        foreach(var b in actions) b.Enabled=true;
        undo.Enabled=undoGains!=null;
        mix.Enabled=password.Enabled=yaw.Enabled=true;
        foreach(var meter in meters) meter.Value=0;
        status.Text=message;
    }

    readonly CheckBox baseRgb=new(){Text="AB6 base",Checked=true}, gripRgb=new(){Text="Grip",Checked=true};
    readonly Label rgbInfo=new(), swatch=new(){TextAlign=ContentAlignment.MiddleCenter};
    readonly System.Windows.Forms.Timer ledTimer=new(){Interval=100};
    MozaLights lights;
    long holdUntil,previewUntil;
    int current=-1;
    static readonly (string Name,int Row,Color Default)[] palette=[
        ("Zero health",17,Color.Red),("Hull hit",12,Color.Red),("Shield hit",13,Color.FromArgb(255,50,20)),
        ("Stick shaker",5,Color.Orange),("High G",8,Color.Orange),("Quantum transition",16,Color.MediumPurple),
        ("Quantum travel",-1,Color.MediumPurple),("Quantum spool",15,Color.MediumPurple),
        ("Boost",6,Color.DeepSkyBlue),("Gunfire",4,Color.Gold),("Touchdown",14,Color.LimeGreen),
        ("Gear lock",10,Color.LimeGreen),("VTOL lock",11,Color.Cyan)];
    record LightSetting(bool Enabled,int Base,int Grip);
    readonly CheckBox[] enabled=new CheckBox[palette.Length];
    readonly Button[,] chips=new Button[palette.Length,2];
    Dictionary<string,LightSetting> ColorsToSave()=>Enumerable.Range(0,palette.Length).ToDictionary(
        i=>palette[i].Name,i=>new LightSetting(enabled[i].Checked,chips[i,0].BackColor.ToArgb(),chips[i,1].BackColor.ToArgb()));
    void LoadColors(Dictionary<string,LightSetting> saved)
    {
        for(int i=0;i<palette.Length;i++)
        {
            var s=saved?.GetValueOrDefault(palette[i].Name);
            enabled[i].Checked=s?.Enabled??true;
            PaintChip(i,0,Color.FromArgb((s?.Base??palette[i].Default.ToArgb()) | unchecked((int)0xff000000)));
            PaintChip(i,1,Color.FromArgb((s?.Grip??palette[i].Default.ToArgb()) | unchecked((int)0xff000000)));
        }
    }
    void PaintChip(int i,int side,Color color)
    {
        var chip=chips[i,side];
        chip.BackColor=color;
        chip.ForeColor=color.R*299+color.G*587+color.B*114>140000?Color.Black:Color.White;
        chip.Text=$"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }
    MozaLights.Colors PairFor(int n)=>n<0?new(null,null):new(chips[n,0].BackColor,chips[n,1].BackColor);
    int Cue(int[] a,bool traveling)
    {
        for(int i=0;i<palette.Length;i++)
        {
            int row=palette[i].Row;
            if(enabled[i].Checked && (row<0?traveling:a[row]>(row==8?7500:0))) return i;
        }
        return -1;
    }
    void BuildLights()
    {
        Place(baseRgb,24,12,125,34);
        Place(gripRgb,157,12,92,34);
        var toggle=Place(new Button {Text="Enable RGB",FlatStyle=FlatStyle.Flat,BackColor=button},253,12,150,35);
        toggle.Click+=(_,_)=>Guard(()=>{
            if(lights==null)
            {
                if(!baseRgb.Checked && !gripRgb.Checked) return;
                lights=new MozaLights(baseRgb.Checked,gripRgb.Checked);
            }
            else { ClearLights(); lights.Dispose(); lights=null; }
            toggle.Text=lights==null?"Enable RGB":"Disable RGB";
            baseRgb.Enabled=gripRgb.Enabled=lights==null;
        });
        Place(swatch,430,12,363,35);
        Place(rgbInfo,24,51,770,29);
        Caption("Event · priority order",24,79,220);
        Caption("Base color",263,79,130);
        Caption("Grip color",421,79,130);
        var parent=host;
        host=Place(new Panel {AutoScroll=true},16,110,785,172);
        for(int i=0;i<palette.Length;i++)
        {
            int n=i,y=3+i*42;
            enabled[i]=Place(new CheckBox {Text=palette[i].Name},8,y,226,34);
            for(int j=0;j<2;j++)
            {
                int side=j;
                chips[i,j]=ActionButton("",247+j*158,y,136,()=>{
                    using var picker=new ColorDialog {FullOpen=true,Color=chips[n,side].BackColor};
                    if(picker.ShowDialog(this)==DialogResult.OK) PaintChip(n,side,picker.Color);
                },teal);
                chips[i,j].AccessibleName=palette[i].Name+(j==0?" base color":" grip color");
            }
            ActionButton("Test LEDs",576,y,133,()=>{
                if(lights==null) { status.Text="Click Enable RGB first."; return; }
                previewUntil=Environment.TickCount64+1500;
                ShowLight(n);
            },teal);
        }
        host=parent;
        LoadColors(null);
        ActionButton("Reset colors",655,287,138,()=>LoadColors(null),ForeColor);
        Caption("Click a color to edit. Uncheck to skip an event. Scroll for more events.",24,289,623);
        ClearLights();
        ledTimer.Tick+=(_,_)=>{
            string info=lights?.Report??"Optional · requires MOZA Device Service and supported RGB zones.";
            if(rgbInfo.Text!=info) { rgbInfo.Text=info; log?.Add("Lighting "+(lights==null?"off":info)); }
            if(previewUntil!=0 && (Environment.TickCount64>=previewUntil || (Program.GetAsyncKeyState(0x7B)&0x8000)!=0)) ClearLights();
        };
        ledTimer.Start();
    }
    void ShowLight(int n)
    {
        current=n;
        lights?.Set(PairFor(n));
        swatch.Text=n<0?"Original colors":palette[n].Name;
        if(lights!=null) log?.Add("RGB requested "+swatch.Text);
        swatch.BackColor=n<0?BackColor:chips[n,0].BackColor;
        swatch.ForeColor=n<0?ForeColor:chips[n,0].ForeColor;
    }
    void ClearLights() { previewUntil=holdUntil=0; ShowLight(-1); }
    void UpdateLights(int[] a,long now,bool traveling,bool nav)
    {
        if(nav && current>=0 && palette[current].Row==4) holdUntil=0;
        int n=Cue(a,traveling);
        if(current>=0 && enabled[current].Checked && now<holdUntil && (n<0 || n>current)) return;
        if(n>=0) holdUntil=now+(n<3?550:180);
        if(current!=n) ShowLight(n);
    }
    sealed class TestStream : IAsyncStreamReader<Frame>
    {
        public Frame Current {get;}=new Frame {Header=new Header {Sequence=1},ForceFeedback=new Feedback {StickShaker=.5f}};
        public Task<bool> MoveNext(CancellationToken token)=>Task.FromResult(false);
    }
    void CheckControls()
    {
        var legacy=new Settings(Enumerable.Repeat(7,18).ToArray(),false,Preferred:Guid.NewGuid(),
            Trigger:new FireTrigger(Guid.NewGuid(),"Private device",1));
        Restore(legacy,false);
        gains[0].Value=11;
        mix.SelectedIndex=1;
        if(gains[0].Value!=7) throw new Exception("Legacy NAV migration failed");
        gains[0].Value=2;
        var preset=SerializeSettings(true);
        if(preset.Contains("Preferred") || preset.Contains("Trigger") || preset.Contains("Private device"))
            throw new Exception("Device data exported");
        gains[0].Value=22;
        Restore(JsonSerializer.Deserialize<Settings>(preset),true);
        if(gains[0].Value!=2 || trigger!=legacy.Trigger || preferred!=legacy.Preferred) throw new Exception("NAV import failed");
        mix.SelectedIndex=0;
        if(gains[0].Value!=11) throw new Exception("SCM import failed");
        try { Restore(legacy with {NavGains=[99]},true); throw new Exception("Invalid import accepted"); }
        catch(InvalidDataException) {}
        Bind(null);
        preferred=null;
        Console.WriteLine("SCM and NAV profiles, migration, portable preset and device privacy passed.");
        int[] before=Strengths();
        foreach(var b in actions) b.Enabled=false;
        batch.Value=17;
        if(!apply.Enabled || !apply.Text.Contains("17%")) throw new Exception("Live apply unavailable");
        ApplyAll();
        if(Strengths().Any(x=>x!=17)) throw new Exception("Bulk setting failed");
        ApplyAll();
        if(!undo.Enabled || !bulkNote.Text.Contains("already")) throw new Exception("Repeat apply failed");
        UndoAll();
        if(!before.SequenceEqual(Strengths())) throw new Exception("Undo failed");
        if(Retryable(StatusCode.Unauthenticated) || Retryable(StatusCode.PermissionDenied))
            throw new Exception("Authentication must not loop");
        sequence=500;
        deadline=1300;
        pending=Task.FromException<bool>(new RpcException(new Status(StatusCode.Unavailable,"test")));
        Advance(1000);
        if(retryAt!=2000 || sequence!=null || pending!=null) throw new Exception("Disconnect failed");
        Advance(1999);
        if(retryAt!=2000) throw new Exception("Backoff failed");
        // Simulate a new stream whose sequence counter has restarted.
        retryAt=0;
        deadline=10000;
        call=new AsyncServerStreamingCall<Frame>(new TestStream(),Task.FromResult(new Metadata()),
            ()=>Status.DefaultSuccess,()=>new Metadata(),()=>{});
        pending=Task.FromResult(true);
        gains[5].Value=5;
        master.Value=100;
        profile[0].Value=100;
        profile[4].Value=100;
        Advance(2050);
        if(sequence!=1 || attempts!=0 || !vibration.Text.Contains("Stick shaker")) throw new Exception("Resume failed");
        Advance(2100);
        if(retryAt!=3100 || meters[5].Value!=0) throw new Exception("Stream end failed");
        Stop("Test");
        if(retryAt!=0 || timer.Enabled) throw new Exception("Retry cancellation failed");
        Console.WriteLine("Bulk settings, undo, disconnect, stream restart, source display and stop passed.");
    }
    internal static void Check()
    {
        Levels[] expected=[new(100,0,0,0,0,0),new(0,200,0,0,0,0),new(0,0,300,0,0,0),
            new(0,0,0,400,0,0),new(0,0,0,0,500,0),new(0,0,0,0,0,600)];
        for(int i=0;i<6;i++)
            if(FlightEffects.Mix(FlightEffects.Sample(i,0),[1,2,3,4,5,6],1)!=expected[i]) throw new Exception("Test isolation failed");
        if(FlightEffects.Mix(FlightEffects.Sample(0,0),new int[6],1)!=default) throw new Exception("Mute failed");
        FlightChecks.Run();
        DebugLog.Check();
        if(!Output.NeedsStart(false,0) || Output.NeedsStart(true,40) || Output.NeedsStart(true,159) ||
           !Output.NeedsStart(true,160)) throw new Exception("Playback timing failed");
        MozaLights.Check();
        var rgb=new int[18];
        using var panel=new Dashboard();
        panel.CheckControls();
        panel.LoadColors(null);
        var binding=new FireTrigger(Guid.NewGuid(),"Test stick",1);
        var saved=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(new Settings([],false,Master:65,Trigger:binding)));
        if(saved.Master!=65 || saved.Trigger!=binding ||
           JsonSerializer.Deserialize<Settings>("{\"Yaw\":true}").Master!=100 ||
           FireTrigger.Rising([false,false],[false,true])!=1) throw new Exception("Trigger settings failed");
        var shots=new Recoil();
        var navFrame=Frame.Parser.ParseFrom(Convert.FromHexString("1A06120462020801"));
        var vessel=navFrame.Vehicle.State;
        vessel.Type=1;
        navFrame.ForceFeedback=new Feedback {Gunfire=1};
        vessel.MasterMode.Mode=2;
        rgb[4]=shots.Read(vessel,10000,false,10);
        panel.UpdateLights(rgb,10,false,false);
        if(panel.current!=9) throw new Exception("SCM shot missing");
        vessel.MasterMode.Mode=1;
        rgb[4]=shots.Read(vessel,10000,true,20);
        panel.UpdateLights(rgb,20,false,true);
        if(panel.current==9 || rgb[4]!=0 || panel.effects.Read(navFrame,false,20)[4]!=0)
            throw new Exception("NAV gunfire suppression failed");
        vessel.MasterMode.Mode=2;
        if(shots.Read(vessel,0,false,30)!=0 || shots.Read(vessel,10000,false,40)!=10000)
            throw new Exception("SCM recovery failed");
        shots=new Recoil();
        Console.WriteLine("SCM to NAV recoil, trigger, lighting and SCM recovery passed.");
        var demoShip=new Ship {ClassName="Eclipse",Type=1};
        int[] sample=new int[18];
        sample[4]=shots.Read(demoShip,0,true,100);
        if(panel.Cue(sample,false)!=9 || FlightEffects.Mix(sample,[0,0,0,0,5],0)!=default ||
           FlightEffects.Mix(sample,[0,0,0,0,5],.5).Gun!=250 ||
           FlightEffects.Mix(sample,[0,0,0,0,25],1.5).Gun!=2500 ||
           shots.Read(demoShip,0,false,150)!=10000 || shots.Read(demoShip,0,false,300)!=0 ||
           shots.Read(demoShip,3200,true,350)!=3200 || shots.Read(null,0,true,400)!=0)
            throw new Exception("Recoil fallback failed");
        Console.WriteLine("Trigger, gunfire LED, global gain, caps and settings passed");
        if(panel.Cue(rgb,false)!=-1 || panel.Cue(rgb,true)!=6) throw new Exception("Idle RGB failed");
        foreach(var (row,expectedCue) in new[]{(14,10),(4,9),(6,8),(15,7),(5,3),(13,2),(12,1),(17,0)})
        {
            rgb[row]=10000;
            if(panel.Cue(rgb,false)!=expectedCue) throw new Exception("RGB priority failed");
        }
        Console.WriteLine("Lighting priorities passed");
        panel.enabled[0].Checked=false;
        panel.PaintChip(1,0,Color.Blue);
        panel.PaintChip(1,1,Color.Yellow);
        var json=JsonSerializer.Serialize(new Settings([],false,Lighting:panel.ColorsToSave()));
        panel.LoadColors(null);
        panel.LoadColors(JsonSerializer.Deserialize<Settings>(json).Lighting);
        if(panel.Cue(rgb,false)!=1 || panel.PairFor(1).Base?.ToArgb()!=Color.Blue.ToArgb() ||
           panel.PairFor(1).Grip?.ToArgb()!=Color.Yellow.ToArgb()) throw new Exception("RGB settings failed");
        Console.WriteLine("Independent base/grip colors, settings and disabled events passed");
        var a=new Controllers.Port(Guid.NewGuid(),true,2,"");
        var b=new Controllers.Port(Guid.NewGuid(),true,2,"");
        if(Controllers.Choose([a,b with {Ffb=false}],null)!=a ||
           Controllers.Choose([a,b],null)!=null || Controllers.Choose([a,b],b.Id)!=b ||
           Controllers.Choose([a],b.Id)!=null) throw new Exception("Duplicate AB6 selection failed");
        if(!Controllers.Matches("MOZA AB6 FFB Base","") || !Controllers.Matches("USB Joystick","AB-6") ||
            Controllers.Matches("MOZA AB9","") || Controllers.Matches("AB60",""))
            throw new Exception("Controller matching failed");
        panel.SetShip("rsi_polaris");
        if(panel.size.SelectedIndex!=3 || panel.classes.Count!=0 || ShipCatalog.Find("RSI_Aurora_MR")!=0 ||
            ShipCatalog.Find("ORIG_M60")!=0 || ShipCatalog.Find("unknown")!=null) throw new Exception("Ship catalog failed");
        panel.classes["ORIG_M60"]=2;
        panel.SetShip("orig_m60");
        if(panel.size.SelectedIndex!=2) throw new Exception("Override failed");
        panel.RefreshDevice();
        Console.WriteLine("Catalog, overrides and status check passed. "+panel.device.Text);
        panel.Stop("Test");
        Console.WriteLine("GUI construction, mute and six isolated effects passed.");
    }
}
