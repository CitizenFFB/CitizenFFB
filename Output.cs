using SharpDX.DirectInput;

sealed class Output(Joystick stick) : IDisposable
{
    readonly List<(Guid type, EffectParameters parameters)> slots = new();
    readonly Effect[] effects = new Effect[5];
    readonly long[] started = new long[5];
    readonly (int,int)[] previous = new (int,int)[5];
    int testSlot=-1;
    long sampled;
    string gain="unknown";
    public string Report {get;private set;}="No nonzero output requested.";
    readonly bool[] playing = new bool[5];

    static Condition Axis(int force) => new()
    {
        PositiveCoefficient = force, NegativeCoefficient = force,
        PositiveSaturation = force, NegativeSaturation = force
    };
    static ConditionSet Pair(int x, int y) => new() { Conditions = [Axis(x), Axis(y)] };
    static PeriodicForce Wave(int magnitude, int period) => new()
    {
        Magnitude = magnitude, Period = period,
        Phase = 0
    };

    public void Initialize(int only = -1)
    {
        testSlot=only;
        try { gain=$"{stick.Properties.ForceFeedbackGain/100.0:0.#}%"; }
        catch(SharpDX.SharpDXException) { }
        int index = 0;
        void Add(Guid type, TypeSpecificParameters data, int[] direction)
        {
            if (only >= 0 && index++ != only) { slots.Add(default); return; }
            var p = new EffectParameters
            {
                Flags = EffectFlags.Cartesian | EffectFlags.ObjectOffsets,
                Axes = [(int)JoystickOffset.X, (int)JoystickOffset.Y],
                Directions = direction, Duration = 250000, Gain = 10000,
                TriggerButton = -1, Parameters = data
            };
            slots.Add((type,p));
        }
        Add(EffectGuid.Friction, Pair(0,0), [0,0]);
        Add(EffectGuid.Damper, Pair(0,0), [0,0]);
        Add(EffectGuid.Sine, Wave(0,40000), [0,10000]);
        Add(EffectGuid.Sine, Wave(0,80000), [10000,0]);
        Add(EffectGuid.Spring, Pair(0,0), [0,0]);
    }

    public void Apply(Program.Levels v)
    {
        if (stick == null) return;
        Update(0,v.X,v.Y);
        Update(1,v.DX,v.DY);
        Update(2,v.Gun,0);
        Update(3,v.Shake,0);
        Update(4,v.Spring,v.Spring);
        long now=Environment.TickCount64;
        if(testSlot>=0 && playing[testSlot] && now-sampled>=100 && now-started[testSlot]>=25)
        {
            sampled=now;
            string state="unavailable", playback="unavailable";
            try { state=stick.GetForceFeedbackState().ToString(); } catch(SharpDX.SharpDXException) { }
            try { playback=effects[testSlot].Status.ToString(); } catch(SharpDX.SharpDXException) { }
            var (x,y)=previous[testSlot];
            Report=$"Output {Math.Max(x,y)/100.0:0.#}% · DI gain {gain} · Effect {playback} · Device {state}";
        }
    }

    internal static bool NeedsStart(bool active,long elapsed)=>!active || elapsed>=160;

    void Update(int index, int x,int y)
    {
        var (type, p) = slots[index];
        if (p == null) return;
        var effect=effects[index];
        if (x==0 && y==0)
        {
            if (playing[index]) effect.Stop();
            playing[index] = false;
            return;
        }
        long now=Environment.TickCount64;
        bool renew=NeedsStart(playing[index],now-started[index]);
        bool changed=previous[index]!=(x,y);
        if(!changed && !renew) return;
        p.Parameters=index switch {2=>Wave(x,40000),3=>Wave(x,80000),_=>Pair(x,y)};
        if(effect==null)
        {
            effect=effects[index]=new Effect(stick,type,p);
            effect.Download();
        }
        else if(changed)
        {
            effect.SetParameters(p,EffectParameterFlags.TypeSpecificParameters);
        }
        previous[index]=(x,y);
        // Two full shaker cycles per renewal. Hardware still expires after 250 ms.
        if(renew)
        {
            effect.Start(1);
            started[index]=now;
            playing[index]=true;
        }
    }

    public void Dispose()
    {
        foreach (var effect in effects)
        {
            if (effect == null) continue;
            try { effect.Stop(); } catch (SharpDX.SharpDXException) { }
            effect.Dispose();
        }
    }
}
