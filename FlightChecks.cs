using Flight;
using Google.Protobuf;

static class FlightChecks
{
    public static void Run()
    {
        void Check(bool ok,string test) { if(!ok) throw new Exception(test); }
        var fx=new FlightEffects();
        var ship=new Ship { Type=1,ClassName="demo",Health=1,Shields=new Shields {Level=1},
            Power=new Power {Engines=true,ShieldGenerators=true,ShieldEmitters=true},
            QuantumTravel=new Quantum {State=2,SpoolRatio=.5f},
            Flight=new Controls { State=new Configuration {Gear=1,Vtol=1}, Instruments=new Instruments {
                Speed=200, AtmosphericDensity=1.225f,VerticalSpeedIndicator=-5,
                GMeter=new Gauge {Current=6}, Boost=new Boost {Engaged=true,Output=.75f} } } };
        ship.Shields.Faces.AddRange(new float[]{1,1,1,1});
        var frame=new Frame { Vehicle=new Vehicle {State=ship} };
        int[] Read(long t)=>fx.Read(Frame.Parser.ParseFrom(frame.ToByteArray()),false,t);
        var a=Read(100);
        Check(a[6]==7500 && a[7]==10000 && a[8]==10000 && a[9]==10000 && a[15]==0,"Flight inputs");
        ship.QuantumTravel.SpoolRatio=.6f;
        ship.Health=.99998f;
        ship.Shields.Level=.9997f;
        a=Read(120);
        Check(a[15]==6000 && a[12]==0 && a[13]==0,"Spool movement and damage noise");
        var idle=new FlightEffects();
        idle.Read(frame.Clone(),false,100);
        ship.QuantumTravel.SpoolRatio=.7f;
        Check(idle.Read(frame.Clone(),false,150)[15]>0 && idle.Read(frame.Clone(),false,450)[15]==0,"Stalled spool");
        Check(a[14]==0 && a[16]==0,"First sample");
        ship.Flight.State=new Configuration {IsLanded=true,Gear=3,Vtol=3};
        ship.Power.Engines=false;
        ship.Health=.9f;
        ship.Shields.Level=.95f;
        ship.Shields.Faces[2]=.8f;
        ship.QuantumTravel.State=4;
        a=Read(150);
        var shieldGain=new int[18];
        shieldGain[13]=5;
        Check(FlightEffects.Mix(a,shieldGain,1,fx.SideShield) is {Gun:0,Shake:>0},"Shield axis");
        Check(a[7]==0 && a[14]==7500 && a[16]>0 && a[10..14].All(x=>x>0),"Transitions");
        a=Read(600);
        Check(a[9]==5000 && a[10..].All(x=>x==0),"Fade");
        ship.Health=0;
        Check(Read(700)[17]==10000 && Read(1300).All(x=>x==0),"Zero health");
        ship.ClassName="other";
        Check(Read(1350).All(x=>x==0),"Class change");
        Check(FlightEffects.Factor(.5,1,80,120,110)==1.1 && FlightEffects.Factor(2,1,80,120,100)==1.2,"Density");
        for(int i=0;i<FlightEffects.Count;i++)
        {
            var sample=FlightEffects.Sample(i,200);
            if(i!=15) sample=FlightEffects.Sample(i,0);
            var gain=new int[FlightEffects.Count];
            gain[i]=5;
            var v=FlightEffects.Mix(sample,gain,1);
            int[] slots=[v.X+v.Y,v.DX+v.DY,v.Gun,v.Shake,v.Spring];
            Check(slots.Count(x=>x>0)==1 && slots[FlightEffects.Slots[i]]>0,"Test channel "+i);
        }
        Console.WriteLine("Flight transitions, profiles and 18 test channels passed.");
    }
}
