using XIVPhotoStudio;
using Phase=XIVPhotoStudio.DisplayTransition.Phase;
var t=new DisplayTransition();
int n=0;
void Test(bool ok){if(!ok)throw new System.Exception($"Fail {n+1}");n++;}
var orig=(3440u,1440u);var goal=(3840u,2160u);
t.Begin(0,4,orig);
Test(t.Busy&&t.Owned&&t.Mode==4);
Test(!t.Ready(0,1,false,false,orig,orig));
Test(!t.Ready(1000,0,false,false,orig,orig));
Test(!t.Ready(2000,0,true,true,orig,orig));
Test(!t.Ready(3000,0,true,false,orig,goal));
Test(!t.Ready(4000,0,true,false,orig,orig));
Test(t.Ready(5000,0,true,false,orig,orig));
t.Set(Phase.Active,5000);
Test(!t.Busy&&t.Owned);
t.Set(Phase.Settling,6000);
Test(!t.Ready(6010,0,true,false,orig,orig));
Test(t.Ready(7010,0,true,false,orig,orig));
t.Set(Phase.Returning,7100);
Test(!t.Ready(7200,1,false,false,goal,goal));
Test(!t.Ready(8200,1,false,false,orig,orig));
Test(t.Ready(9200,1,false,false,orig,orig));
Test(!t.Expired(17099)&&t.Expired(17100));
t.Set(Phase.Idle,20000);Test(!t.Owned&&!t.Busy);
t.Begin(0,8,orig);t.Set(Phase.Returning,100);Test(t.Busy&&t.Original==orig);
var r=new ResizeCheck();r.Start(0,goal,goal);
Test(!r.Retry(900,goal,orig,2));Test(r.Retry(950,orig,orig,2));Test(!r.Retry(1000,orig,orig,2));
r.Start(0,goal,orig);Test(!r.Retry(900,orig,orig,1));
var m=new OutputMonitor();m.Start(0,3840,2160);
Test(m.Check(15000,3440,1440)==OutputMonitor.Result.Timeout);
m.Start(0,3840,2160);for(int i=0;i<=14;i++)Test(m.Check(i*100,3840,2160)==OutputMonitor.Result.Waiting);
Test(m.Check(1500,3840,2160)==OutputMonitor.Result.Stable);
Test(Presets.RestoreOnExit(true,false,true,true));Test(Presets.Size(4)==goal);
foreach(var (k,height,narrow,wide,auto) in new (int,uint,uint,uint,uint)[]{
    (2,1440,2560,3360,3440),(4,2160,3840,5040,5160),
    (6,3240,5760,7560,7740),(8,4320,7680,10080,10320)}){
    Test(Presets.Resolve(k,0,orig)==(narrow,height));
    Test(Presets.Resolve(k,1,orig)==(wide,height));
    Test(Presets.Resolve(k,2,orig)==(auto,height));
    Test(Presets.Resolve(k,2,(1920,1080))==(narrow,height));
    Test(Presets.Resolve(k,2,default)==default);
    Test(Presets.Resolve(k,1,default)==(wide,height));
}
Test(Presets.Resolve(4,2,(2560,1351))==(4092,2160));
Test(Presets.Resolve(8,2,(uint.MaxValue,1))==default);
Test(Presets.NormalizeAspect(3)==0 && Presets.NormalizeAspect(-1)==0);
Test(Presets.Resolve(4,1,orig)!=Presets.Resolve(4,2,orig));
var ultrawide=Presets.Resolve(4,2,orig);
Test(ResizeCheck.Outer(ultrawide,orig,3440,1440)==(5160,2160));
Test(ResizeCheck.Outer(ultrawide,(5176,2199),5176,2199)==(5160,2160));
Test(ResizeCheck.Outer(ultrawide,orig,3456,1479)==(5176,2199));
Test(ResizeCheck.Outer(ultrawide,orig,3464,1498)==(5184,2218));
Test(ResizeCheck.Outer(ultrawide,default,3440,1440)==(5160,2160));
Test(ResizeCheck.Outer(ultrawide,orig,3424,1401)==(5160,2160));
System.Console.WriteLine($"{n} checks passed");
