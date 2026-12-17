using PortraitStudio;
using System.Buffers.Binary;

var count=0;
var scrub=new FrameScrub();
foreach(var frame in new[]{280f,160f,79.5f,0f}){
    scrub.Move(10,416,frame);
    Check(FrameScrub.Plan(true,284.080f,frame)==FrameScrub.Seek.Absolute,"reverse drag seeks without mouse release");
}
Check(FrameScrub.Plan(false,284.080f,scrub.Commit()!.Value)==FrameScrub.Seek.Absolute && !scrub.Active,"release performs absolute seek to zero");
Check(FrameScrub.Plan(true,284.080f,300)==FrameScrub.Seek.Advance,"forward preview still active");
Check(FrameScrub.Plan(true,float.NaN,11)==FrameScrub.Seek.Hold,"no invalid delta during reload");
Check(FrameScrub.Plan(false,22,21)==FrameScrub.Seek.Absolute,"manual step remains immediate");
scrub.Move(42,416,280);
Check(scrub.PreviewDue(100),"reverse preview immediately");
scrub.Presented(100,true);
scrub.Retarget(200);scrub.Retarget(150);
Check(!scrub.PreviewDue(120) && scrub.PreviewDue(133) && scrub.Target==150,"latest reverse target after reload");
scrub.Presented(133,true);
Check(!scrub.PreviewDue(170),"no restart at rest");
scrub.Retarget(37);
Check(scrub.Commit()==37 && !scrub.PreviewDue(200),"release bypasses preview limit");
scrub.Move(42,175,127.639f);
scrub.Move(42,175,63.25f);
Check(scrub.Target==63.25f && scrub.Duration(42,0)==175,"reverse drag survives stale frame and duration");
Check(FrameScrub.ForwardDelta(127.639f,63.25f)==0,"reverse seeks absolutely");
Check(FrameScrub.ForwardDelta(63.25f,64)==.75f,"preview forward delta");
Check(scrub.Commit()==63.25f && scrub.Commit()==null,"commit release once");
scrub.Move(42,175,-1);Check(scrub.Commit()==0,"reverse to first frame");
scrub.Move(42,175,200);Check(scrub.Commit()==175,"clamp last");
scrub.Move(42,175,55);scrub.Duration(43,90);Check(!scrub.Active,"cancel on pose switch");
scrub.Move(42,175,87);scrub.Move(42,175,32);scrub.Move(42,175,42);Check(scrub.Commit()==42,"reverse direction twice");
Check(PoseLabel.Format("","Dance",12).Contains("Dance"),"use emote name");
Check(PoseLabel.Format("","",9)=="#9","missing name fallback");
Check(PoseLabel.Format("Dance","Dance",1)=="Dance  #1","avoid duplicate names");
Check(PoseLabel.Format("Pose","Skill",2).Contains("Skill"),"include action name");
Check(NumericControl.Frame(20.999f,0,55)==20.999f,"fractional frame");
Check(NumericControl.Frame(-1,0,55)==0,"first frame");
Check(NumericControl.Frame(56,54,55)==55,"last frame");
Check(NumericControl.Frame(99,10,0)==11,"unknown duration");
Check(NumericControl.Frame(float.NaN,10,55)==10,"invalid frame");
Check(!PartyHistory.Other("Rika Hashbrowns"," Rika Hashbrowns "), "exclude self");
Check(!PartyHistory.Other("", "Player One"), "wait for local identity");
Check(PartyHistory.Other("Me","Other"),"allow teammate");
var history = new List<PartyKey>();
void AddParty(string n,string id) => PartyHistory.Add(history,new PartyKey(n,1,2,id),x=>x);
AddParty("One","a"); AddParty("Two","b"); Check(history.Count==2,"retain previous party");
AddParty("One","a"); Check(history.Count==2 && history[0].Name=="One","deduplicate");
AddParty("One","c"); Check(history.Count==3,"keep new portrait");
for(int j=0;j<105;j++) AddParty("Test",j.ToString()); Check(history.Count==100 && history.Last().Id=="5","bounded history");
void Check(bool ok,string label) { if (!ok) throw new Exception(label); Console.WriteLine("PASS " + label); count++; }
if (args.Length == 2 && args[0] == "reopen")
{
    var collection = new CollectionStore(args[1]);
    if (collection.Items.Count != 2 || !collection.Items.Any(x => x.Name == "新名稱")) Environment.Exit(3);
    return;
}
var dir=Path.Combine(Path.GetTempPath(),"portrait-studio-test-"+Guid.NewGuid());
try
{
    // Independent HTPS v1 vector, including nonzero values in every group.
    var raw=Convert.FromHexString("485450530100003C003800BC003C00340038003A003CF6FF7B34120000204102003800B8003400B40102034B5A00A6FF0A0B0C32110022003300");
    var code=Convert.ToBase64String(raw);
    var preset=PortraitPreset.FromExportedString(code)!;
    Check(preset != null && preset.BannerFrame==34 && preset.BannerDecoration==51 && preset.CameraZoom==123 && preset.AnimationProgress==10,"HTPS v1 fields");
    Check(preset!.ToExportedString()==code,"byte-exact HTPS round trip");
    Check(PortraitPreset.FromExportedString("abc")==null && PortraitPreset.FromExportedString(Convert.ToBase64String(raw[..^1]))==null,"malformed or truncated code rejected");
    var invalid=(byte[])raw.Clone(); invalid[4]=2;
    Check(PortraitPreset.FromExportedString(Convert.ToBase64String(invalid))==null,"future version rejected");
    invalid=(byte[])raw.Clone(); BinaryPrimitives.WriteSingleLittleEndian(invalid.AsSpan(27),float.NaN);
    Check(PortraitPreset.FromExportedString(Convert.ToBase64String(invalid))==null,"nonfinite timeline rejected");
    var store=new CollectionStore(dir);
    var e=new Entry(code,"樣本",DateTimeOffset.UtcNow,"Plate",Preview:[1,2,3]);
    Check(store.Capture(e) && !store.Capture(e with {Name="second player"}),"duplicate capture");
    store.Edit(e.Id,x=>x with {Name="新名稱", Favorite=true, Tags="H1"});
    var reload=new CollectionStore(dir);
    Check(reload.Items.Single() is {Name:"新名稱",Favorite:true,Tags:"H1"} && File.ReadAllBytes(reload.PreviewFile(reload.Items.Single())!).SequenceEqual(new byte[]{1,2,3}),"new instance sees saved metadata and image");
    var second=preset with { CameraZoom=100 };
    var e2=e with {Code=second.ToExportedString(),Source="Duty"};
    Check(reload.Capture(e2),"second client capture");
    var third=preset with { CameraZoom=101 };
    var e3=new Entry(third.ToExportedString(),"獨立圖",DateTimeOffset.UtcNow,"Duty",Preview:[4,5,6]);
    Check(store.Capture(e3),"unique preview capture");
    var uniqueImagePath = store.PreviewFile(store.Items.Single(x => x.Id == e3.Id))!;
    store.Delete(e3.Id);
    Check(!File.Exists(uniqueImagePath),"delete removes orphaned PNG image");
    store.Backup();
    var sharedImagePath = store.PreviewFile(store.Items.Single(x => x.Id == e.Id))!;
    store.Delete(e.Id);
    Check(store.Items.Count==1 && store.Items[0].Id==e2.Id,"concurrent instances preserve unrelated changes");
    Check(File.Exists(sharedImagePath),"delete keeps shared PNG image");
    File.WriteAllText(Path.Combine(dir,"collection-v1.json.interrupted.tmp"),"{");
    Check(new CollectionStore(dir).Items.Count==1,"interrupted temporary file ignored");
    store.Restore();
    Check(store.Items.Count==2,"backup restores items and images");
    File.WriteAllText(store.BackupPath,"{\"Version\":77,\"Items\":[]}");
    try {store.Restore(); throw new Exception("invalid backup accepted");} catch(InvalidDataException){}
    Check(new CollectionStore(dir).Items.Count==2,"invalid restore leaves original intact");
    var child = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
    if (Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet")
        child.ArgumentList.Add(System.Reflection.Assembly.GetExecutingAssembly().Location);
    child.ArgumentList.Add("reopen"); child.ArgumentList.Add(dir);
    using var reader=System.Diagnostics.Process.Start(child)!; reader.WaitForExit();
    Check(reader.ExitCode==0,"separate process opens collection");
    foreach(var step in new[]{.01f,.1f,.5f,1f})
        Check(Math.Abs(NumericControl.Constrain(1+step,1,0,3,false)-1-step)<.00001 &&
              Math.Abs(NumericControl.Constrain(1-step,1,0,3,false)-1+step)<.00001,$"plus/minus {step}");
    Check(NumericControl.Constrain(210,1,0,200,true)==200 &&
        NumericControl.Constrain(-5,1,0,200,true)==0 && NumericControl.Constrain(10.6f,1,0,200,true)==11,"integer limits and precision");
    Check(NumericControl.Constrain(float.NaN,1,0,2,false)==1,"nonfinite input keeps current value");
    var migrated = store.CopyTo(Path.Combine(dir,"new-location"));
    Check(migrated.Items.Count == store.Items.Count && migrated.Items.Any(x=>x.Name=="新名稱"),"migration includes legacy metadata");
    var image = migrated.Items.First(x=>x.ImageKey != null);
    Check(File.ReadAllBytes(migrated.PreviewFile(image)!).SequenceEqual(new byte[]{1,2,3}),"migration includes PNG bytes");
    Check(new CollectionStore(dir).Items.Count==2,"source retained after migration");
    Check(store.CopyTo(migrated.Folder).Items.Count==2,"migration retry deduplicates");
    migrated.Edit(image.Id, e=>e with {Job=38,Race=8});
    Check(new CollectionStore(migrated.Folder).Items.Single(x=>x.Id==image.Id) is {Job:38,Race:8},"source job and race persist");
    Check(ImportSelection.Skipped(ImportFlags.All, ImportFlags.BannerBg) == ImportFlags.BannerBg,"unavailable background preserves all other selected fields");
    Check(ImportSelection.Skipped(ImportFlags.All, ImportFlags.BannerTimeline) == (ImportFlags.BannerTimeline | ImportFlags.AnimationProgress),"unavailable pose also preserves current time");
    Check(ImportSelection.Skipped(ImportFlags.CameraPosition, ImportFlags.BannerBg) == ImportFlags.None,"camera-only import ignores unavailable background");
    Console.WriteLine($"{count} tests passed");
}
finally { if(Directory.Exists(dir)) Directory.Delete(dir,true); }
