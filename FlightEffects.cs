using Flight;
using Levels = Program.Levels;

sealed class FlightEffects
{
    public const int Count=18;
    public static readonly int[] Slots=[0,0,1,1,2,3,3,4,0,0,2,3,3,2,2,3,2,3];
    static readonly int[] Duration=[0,0,0,0,0,0,0,0,0,900,200,240,220,140,300,0,400,500];
    readonly long[] ends=new long[Count];
    readonly int[] peaks=new int[Count];
    Ship previous;
    long spoolUntil;
    public bool SideShield { get; private set; }
    public static string Key(Ship s)=>s?.Type==1 ? (string.IsNullOrEmpty(s.ClassName)?s.Name:s.ClassName) : "";
    static double Safe(double x)=>double.IsFinite(x)?x:0;
    static int Unit(double x)=>(int)Math.Round(Math.Clamp(Safe(x),0,1)*10000);
    public static double Density(Ship ship)=>Math.Max(0,Safe(ship?.Flight?.Instruments?.AtmosphericDensity??0));
    public static double Factor(double density,double full,double space,double atmosphere,double size)
        =>size*(space+(atmosphere-space)*Math.Clamp(density/full,0,1))/10000;

    public int[] Read(Frame frame,bool yaw,long now)
    {
        var v=Program.Map(frame.ForceFeedback,yaw,100);
        var a=new int[Count];
        a[0]=v.X; a[1]=v.Y; a[2]=v.DX; a[3]=v.DY; a[4]=v.Gun; a[5]=v.Shake;
        var s=frame.Vehicle?.State;
        if(Recoil.InNav(s)) a[4]=0;
        var old=previous;
        previous=s;
        if(Key(s)=="" || Key(s)!=Key(old)) { old=null; Array.Clear(ends); spoolUntil=0; }
        if(s?.Type!=1) return a;
        void Pulse(int i,double strength=1)
        {
            ends[i]=now+Duration[i];
            peaks[i]=Unit(strength);
        }
        var cfg=s.Flight?.State;
        var inst=s.Flight?.Instruments;
        var q=s.QuantumTravel;
        bool dead=s.HasHealth && s.Health==0;
        if(dead)
        {
            if(old is {HasHealth:true,Health:>0}) { Array.Clear(ends); Pulse(17); }
            Array.Clear(a);
        }
        else
        {
            if(q?.State!=4 && cfg?.IsLanded!=true && inst!=null)
            {
                if(inst.Boost is {Engaged:true} boost) a[6]=Unit(boost.Output);
                a[7]=Unit(Density(s)/1.225*Math.Pow(inst.Speed/200.0,2));
                a[8]=Unit((Math.Abs(inst.GMeter?.Current??0)-1)/5.0);
            }
            if(s.Power?.Engines==true) { a[9]=10000; ends[9]=0; }
            else if(s.Power?.Engines==false && old?.Power?.Engines==true) Pulse(9);
            // A drive can sit partially charged while waiting for alignment.
            if(q is {State:2 or 3,SpoolRatio:>0 and <1} && old?.QuantumTravel is {} priorDrive)
            {
                if(q.SpoolRatio>priorDrive.SpoolRatio+.0001f) spoolUntil=now+250;
                if(q.SpoolRatio<priorDrive.SpoolRatio-.0001f) spoolUntil=0;
                if(now<spoolUntil) a[15]=Unit(q.SpoolRatio);
            }
            else spoolUntil=0;
            if(old?.QuantumTravel is {State:>0} prior && q is {State:>0} && (prior.State==4)!=(q.State==4)) Pulse(16);
            if(old?.Flight?.State is {} before && cfg!=null)
            {
                if(before.Gear>0 && cfg.Gear is 1 or 3 && cfg.Gear!=before.Gear) Pulse(10);
                if(before.Vtol>0 && cfg.Vtol is 1 or 3 && cfg.Vtol!=before.Vtol) Pulse(11);
                if(!before.IsLanded && cfg.IsLanded)
                    Pulse(14,.25+Math.Max(0,-(old.Flight.Instruments?.VerticalSpeedIndicator??0))/10);
            }
            // Ignore sub-0.1 percentage point fluctuations and leave a gap between impacts.
            if(old is {HasHealth:true} && s.HasHealth && old.Health-s.Health>=.001f && now>=ends[12])
                Pulse(12,.25+10*(old.Health-s.Health));
            if(old?.Shields is {} prev && s.Shields is {} shield && prev.Level-shield.Level>=.001f && now>=ends[13] &&
               s.Power?.ShieldGenerators!=false && s.Power?.ShieldEmitters!=false)
            {
                SideShield=false;
                if(prev.Faces.Count==4 && shield.Faces.Count==4)
                {
                    float Drop(int n)=>prev.Faces[n]-shield.Faces[n];
                    SideShield=Math.Max(Drop(2),Drop(3))>Math.Max(0,Math.Max(Drop(0),Drop(1)));
                }
                Pulse(13,.3+8*(prev.Level-shield.Level));
            }
        }
        for(int i=9;i<Count;i++)
            if(ends[i]>now && (dead==(i==17))) a[i]=(int)(peaks[i]*(ends[i]-now)/Duration[i]);
        return a;
    }

    public static int[] Sample(int row,long elapsed)
    {
        var a=new int[Count];
        long t=elapsed%1000;
        a[row]=Duration[row]>0 ? (int)Math.Max(0,10000*(Duration[row]-t)/Duration[row])
            : row==15 ? (int)(t*10) : 10000;
        return a;
    }

    public static Levels Mix(int[] a,int[] gain,double factor,bool sideShield=false)
    {
        int V(int i)=>i<gain.Length?(int)Math.Round(a[i]*Math.Clamp(gain[i],0,25)*factor/100):0;
        int Cap(int x)=>Math.Clamp(x,0,2500);
        int friction=V(8)+V(9);
        return new(Cap(V(0)+friction),Cap(V(1)+friction),Cap(V(2)),Cap(V(3)),
            Cap(V(4)+V(10)+(sideShield?0:V(13))+V(14)+V(16)),
            Cap(V(5)+V(6)+V(11)+V(12)+(sideShield?V(13):0)+V(15)+V(17)),Cap(V(7)));
    }
}
