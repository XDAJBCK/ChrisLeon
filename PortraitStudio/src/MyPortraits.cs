using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace PortraitStudio;
public sealed partial class Plugin
{
    private string ownFeedback="";
    private long ownFeedbackUntil;
    private unsafe void OwnOverlay()
    {
        if(!player.IsLoaded)return;
        var editor=gui.GetAddonByName("BannerEditor");
        if(!editor.IsNull && editor.IsVisible)return;
        var window=gui.GetAddonByName("BannerList");
        if(!window.IsNull && window.IsReady && window.IsVisible){
            DrawCaptureBar((AtkUnitBase*)window.Address,true);
            return;
        }
        var ui=AgentModule.Instance();
        if(ui==null)return;
        var agent=ui->GetAgentByInternalId(AgentId.BannerList);
        if(agent==null || !agent->IsAgentActive())return;
        var id=agent->GetAddonId();
        var manager=RaptureAtkUnitManager.Instance();
        if(manager==null || id==0 || id>ushort.MaxValue)return;
        var native=manager->GetAddonById((ushort)id);
        if(native==null || !native->IsReady || !native->IsVisible)return;
        DrawCaptureBar(native,true);
    }

    private void Feedback(string message)
    {
        status=ownFeedback=message;
        ownFeedbackUntil=Environment.TickCount64+2600;
    }

    private unsafe void CaptureSelected(AtkUnitBase* native,bool copy)
    {
        Feedback(T("請先在肖像列表選取已儲存的肖像","Select a saved portrait first","保存済みのポートレートを選択してください"));
        if(!CheckOwner() || native->UldManager.NodeList==null)return;
        var sets=RaptureGearsetModule.Instance();
        var banners=BannerModule.Instance();
        if(sets==null || banners==null || banners->Data==null)return;
        AtkComponentList* list=null;
        AtkComponentPortrait* portrait=null;
        for(int i=0;i<native->UldManager.NodeListCount;i++){
            var node=native->UldManager.NodeList[i];
            if(node==null || (int)node->Type<1000)continue;
            var component=node->GetComponent();
            if(component==null)continue;
            switch(component->GetComponentType()){
                case ComponentType.List:
                case ComponentType.TreeList:
                    var candidate=(AtkComponentList*)component;
                    if(candidate->SelectedItemIndex>=0 && candidate->SelectedItemIndex<candidate->ListLength &&
                       (list==null || candidate->ListLength>list->ListLength))list=candidate;
                    break;
                case ComponentType.Portrait: portrait=(AtkComponentPortrait*)component;break;
            }
        }
        if(list==null || list->SelectedItemIndex>=sets->Entries.Length || list->SelectedItemIndex>=sets->NumGearsets)return;
        int slot=sets->ResolveIdFromEnabledIndex((byte)list->SelectedItemIndex);
        if((uint)slot>=(uint)sets->Entries.Length)return;
        ref var set=ref sets->Entries[slot];
        if(!set.Flags.HasFlag(RaptureGearsetModule.GearsetFlag.Exists) ||
            set.BannerIndex==0 || set.BannerIndex>banners->Data->Entries.Length)return;
        var banner=set.GetBanner();
        if(banner==null || banner->BannerIndex!=set.BannerIndex-1)return;
        var code=PortraitPreset.FromSaved(*banner).ToExportedString();
        if(PortraitPreset.FromExportedString(code)==null)return;
        if(copy){
            ImGui.SetClipboardText(code);
            Feedback(T("已複製代碼","Code copied","コピーしました")+" · "+set.NameString);
            return;
        }
        var entry=new Entry(code,set.NameString,DateTimeOffset.UtcNow,"Own",Job:set.ClassJob,Race:banner->Race);
        SaveEntry(entry);
        Feedback(status+" · "+set.NameString);
        if(portrait==null || previews.ContainsKey(entry.Id) ||
           library.Items.Any(x=>x.Code==code && x.ImageKey!=null))return;
        var image=portrait->CharacterImageNode;
        if(image==null || image->PartsList==null || image->PartsList->Parts==null ||
           image->PartId>=image->PartsList->PartCount)return;
        var asset=image->PartsList->Parts[image->PartId].UldAsset;
        if(asset==null)return;
        var tex=asset->AtkTexture.GetKernelTexture();
        if(tex!=null && tex->D3D11ShaderResourceView!=null && tex->ActualWidth>0 && tex->ActualHeight>0)
            previews[entry.Id]=Snapshot(tex);
    }
}
