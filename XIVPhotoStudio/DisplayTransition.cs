namespace XIVPhotoStudio;

// A config value may change before the game has rebuilt its window.
internal sealed class DisplayTransition
{
    internal enum Phase { Idle, Entering, Active, Settling, Returning }
    internal Phase State { get; private set; }
    internal bool Owned => State!=Phase.Idle;
    internal bool Busy => State is Phase.Entering or Phase.Settling or Phase.Returning;
    internal int Mode {get; private set;}
    internal (uint w,uint h) Original {get;private set;}
    private long started, since;
    private (uint w,uint h) last;
    internal void Begin(long now,int mode,(uint,uint) original){
        Original=original; Mode=mode; Set(Phase.Entering,now);
    }
    internal void Set(Phase phase,long now){
        State=phase; started=since=now; last=default;
    }
    internal bool Expired(long now)=>now-started>=10000;
    internal bool Ready(long now,uint screen,bool caption,bool pending,(uint,uint) client,(uint,uint) output){
        bool returning=State==Phase.Returning;
        bool matches=returning ? screen==1 && !caption && output==Original :
            screen==0 && caption && client==output;
        if(!matches || pending || output==default || client==default){
            last=default;since=now;return false;
        }
        if(last!=output){last=output;since=now;return false;}
        return now-since>=1000;
    }
}
