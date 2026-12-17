using Dalamud.Bindings.ImGui;
using Lumina.Excel.Sheets;
using FFXIVClientStructs.FFXIV.Client.Game.UI;

namespace PortraitStudio;

public sealed partial class Plugin
{
    private string PoseName(ushort id)
    {
        if (!data.GetExcelSheet<BannerTimeline>().TryGetRow(id,out var row)) return $"#{id}";
        var title=row.Name.ToString().Trim();
        var extra=row.AdditionalData;
        var source=extra.TryGetValue<Emote>(out var emote) ? emote.Name.ToString().Trim() :
            extra.TryGetValue<Lumina.Excel.Sheets.Action>(out var action) ? action.Name.ToString().Trim() : "";
        return PoseLabel.Format(title,source,id);
    }

    private unsafe string PoseReason(ushort id,byte job)
    {
        if (data.GetExcelSheet<BannerTimeline>().TryGetRow(id,out var row))
        {
            if (row.AcceptClassJobCategory.RowId>0 && job>0 && job<Jobs.Length &&
                row.AcceptClassJobCategory.ValueNullable is {} cat &&
                typeof(ClassJobCategory).GetProperty(Jobs[job])?.GetValue(cat) is false)
                return T("目前職業無法使用","Unavailable for this job","現在のジョブでは使用不可");
            if (player.IsLoaded && row.AdditionalData.TryGetValue<Emote>(out var emote) &&
                emote.UnlockLink!=0 && UIState.Instance()!=null && !UIState.Instance()->IsUnlockLinkUnlocked(emote.UnlockLink))
                return T("未解鎖","Not unlocked","未修得");
        }
        return T("目前不可用","Currently unavailable","現在使用不可");
    }

    private unsafe void ShowPose(ushort id)
    {
        var label=T("動作","Pose","ポーズ")+"  "+PoseName(id);
        if (Editor(out var s,out _) && id!=s->CharaView->GetCharacter()->Timeline.BannerTimelineRowId &&
            EditorImport.GetUnlockedIndex(&s->Poses,id)<0)
            label+=" · "+PoseReason(id,s->CharaView->PortraitCharacterData.ClassJobId)+
                T("（套用時保留原動作）"," (current pose kept)","（現在のポーズを維持）");
        ImGui.TextWrapped(label.Replace("%","%%"));
    }
}
