using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace PortraitStudio;

public sealed partial class Plugin
{
    private readonly Dictionary<string, float> defaults = [];
    private static unsafe Vector3 Target(CharaViewPortrait* v) =>
        new(v->CameraTarget.X, v->CameraTarget.Y, v->CameraTarget.Z);
    private static unsafe Vector3 Position(CharaViewPortrait* v) =>
        new(v->CameraPosition.X, v->CameraPosition.Y, v->CameraPosition.Z);

    private static unsafe void PlaceCamera(CharaViewPortrait* v, Vector3 position, Vector3 target)
    {
        v->CameraPosition.X = position.X;
        v->CameraPosition.Y = position.Y;
        v->CameraPosition.Z = position.Z;
        v->CameraTarget.X = target.X;
        v->CameraTarget.Y = target.Y;
        v->CameraTarget.Z = target.Z;
        v->ApplyCameraPositions();
    }

    private static unsafe void Pan(CharaViewPortrait* v, float value, bool horizontal)
    {
        var target = Target(v);
        var next = target;
        if (horizontal) next.X = value; else next.Y = value;
        PlaceCamera(v, next + (Position(v) - target), next);
    }

    private unsafe void ReadDefaults(CharaViewPortrait* v)
    {
        var c = v->GetCharacter();
        if (c == null) return;
        defaults.Clear();
        if (PortraitCamera.TryRead(Position(v), Target(v), out var camera))
        {
            defaults["yaw"] = camera.Yaw;
            defaults["pitch"] = camera.Pitch;
            defaults["dist"] = camera.Distance;
        }
        defaults["x"] = v->CameraTarget.X; defaults["y"] = v->CameraTarget.Y;
        defaults["zoom"] = v->CameraZoom; defaults["rot"] = v->ImageRotation;
        defaults["hx"] = c->LookAt.BannerHeadDirection.X; defaults["hy"] = c->LookAt.BannerHeadDirection.Y;
        defaults["ex"] = c->LookAt.BannerEyeDirection.X; defaults["ey"] = c->LookAt.BannerEyeDirection.Y;
        defaults["time"] = v->GetAnimationTime();
    }

    private unsafe void UndoButton(string label)
    {
        ImGui.BeginDisabled(history.Count == 0);
        if (ImGui.Button(label) && history.Count > 0 && Editor(out var s, out _))
        {
            var previous = history[^1];
            if (Apply(previous.Preset, ImportFlags.All, false))
            {
                history.RemoveAt(history.Count - 1);
                if (status == AppliedText) s->SetHasChanged(previous.Dirty);
            }
        }
        ImGui.EndDisabled();
    }

    private unsafe void DrawCompactEditor()
    {
        var native = gui.GetAddonByName("BannerEditor");
        if (native.IsNull || !native.IsReady || !native.IsVisible) return;
        using var theme = new Glass();
        var addon = (AddonBannerEditor*)native.Address;
        var vp = ImGui.GetMainViewport();
        var style = ImGui.GetStyle();
        float gap = style.ItemSpacing.X;
        float width = Math.Min(vp.Size.X, Math.Max(580f, ImGui.GetFontSize() * 36f));
        float fieldsHeight = 11f * ImGui.GetFrameHeightWithSpacing() + style.ItemSpacing.Y * 2f + 4f;
        float height = Math.Min(vp.Size.Y, PanelHeight() + ImGui.GetFrameHeightWithSpacing() + fieldsHeight + 2f * style.WindowPadding.Y);
        float left = addon->X - width - gap;
        float right = addon->X + addon->GetScaledWidth(true) + gap;
        float x = left, y = addon->Y;
        if (left < 0)
        {
            if (right + width <= vp.Size.X) x = right;
            else
            {
                x = addon->X;
                float below = addon->Y + addon->GetScaledHeight(true) + gap;
                y = below + height <= vp.Size.Y ? below : addon->Y - height - gap;
            }
        }
        ImGui.SetNextWindowPos(vp.Pos + new Vector2(Math.Clamp(x, 0, Math.Max(0, vp.Size.X - width)), Math.Clamp(y, 0, Math.Max(0, vp.Size.Y - height))));
        ImGui.SetNextWindowSize(new Vector2(width, height));
        bool show = ImGui.Begin("###PortraitStudioQuickEdit", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove |
            ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing);
        try
        {
            if (!show) return;
            ImGui.BeginDisabled(!Editor(out var state, out var editorAddon));
            UndoButton(T("撤銷", "Undo", "元に戻す"));
            ImGui.EndDisabled();
            ImGui.SameLine();
            if (ImGui.Button(T("完整編輯", "Full editor", "詳細編集")))
            {
                compact = false;
                open = selectEditor = true;
                scrub.Reset();
                return;
            }
            ImGui.SameLine();
            if (ImGui.Button("×##dismiss")) { compact = false; scrub.Reset(); return; }
            if (Editor(out state, out editorAddon))
            {
                DrawTimeline(state->CharaView);
                if (Editor(out var current, out var currentAddon) && current == state &&
                    current->CharaView != null && current->CharaView->GetCharacter() != null)
                {
                    ImGui.Separator();
                    DrawFieldControls(current->CharaView, currentAddon);
                }
            }
            else if (scrub.Active) PendingSlider();
            else ImGui.TextDisabled(T("等待動作載入…", "Loading pose…", "読み込み中…"));
        }
        finally { ImGui.End(); }
    }

    private float editorHeight;
    private void EditPage()
    {
        if (start == null) editorHeight = 0;
        float top = editorTop = ImGui.GetCursorPosY();
        if (DrawEditorControls()) editorHeight = ImGui.GetCursorPosY() - top;
        else if (editorHeight > 0)
        {
            // Keep the scroll range intact across a transient native pose reload.
            var gap = top + editorHeight - ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y;
            if (gap > 0) ImGui.Dummy(new Vector2(1, gap));
        }
    }

    private unsafe bool DrawEditorControls()
    {
        if (!Editor(out var s, out var a) || start == null)
        {
            if (start != null && scrub.Active) DrawPendingPanel();
            else if (start == null) EditorHint();
            else ImGui.TextDisabled(T("等待動作載入…", "Loading pose…", "読み込み中…"));
            return false;
        }
        var v = s->CharaView;
        var c = v->GetCharacter();
        if (c == null) { EditorHint(); return false; }
        if (ImGui.Button(T("重設整個肖像", "Reset portrait", "全体をリセット")))
        { Apply(start, ImportFlags.All); if (status == AppliedText) s->SetHasChanged(originalDirty); }
        ImGui.SameLine();
        UndoButton(T("撤銷上一步", "Undo last edit", "ひとつ戻す"));
        ImGui.SameLine();
        if (ImGui.Button(T("另存至收藏", "Save as new preset", "別名で保存")))
        {
            var rt = FFXIVClientStructs.FFXIV.Client.Graphics.Render.RenderTargetManager.Instance();
            Capture(v, s->BannerEntry.BannerFrame, s->BannerEntry.BannerDecoration, DateTime.Now.ToString("g"),
                "Editor", rt == null ? null : rt->GetCharaViewTexture(v->ClientObjectIndex));
        }
        if (editing != null && library.Items.Any(x => x.Id == editing) &&
            ImGui.Button(T("更新此收藏", "Update selected preset", "選択したプリセットを更新")))
        {
            var newCode = PortraitPreset.FromState().ToExportedString();
            try
            {
                library.Edit(editing, old => old.Code == newCode ? old :
                    old with { Code = newCode, ImageKey = null, Preview = null });
                var updated = library.Items.FirstOrDefault(x => x.Code == newCode);
                if (updated != null)
                {
                    var rt = FFXIVClientStructs.FFXIV.Client.Graphics.Render.RenderTargetManager.Instance();
                    Capture(v, s->BannerEntry.BannerFrame, s->BannerEntry.BannerDecoration, updated.Name,
                        updated.Source, rt == null ? null : rt->GetCharaViewTexture(v->ClientObjectIndex));
                    Pick(updated); editing = updated.Id;
                }
            }
            catch (InvalidOperationException)
            {
                status = T("收藏庫已有相同代碼的紀錄。", "Another saved preset already has this code.", "同じコードのプリセットが既に存在します。");
            }
        }
        ImGui.SameLine();
        if (ImGui.Checkbox(T("輔助線", "Guides", "補助線"), ref config.Grid)) Save();
        // A missing timeline or unknown duration must not shift the camera controls.
        panelOffset = ImGui.GetCursorPosY() - editorTop;
        var height = PanelHeight();
        bool visible = ImGui.BeginChild("##timelinePanel", new Vector2(0, height), false,
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        try { if (visible) DrawTimeline(v); }
        finally { ImGui.EndChild(); }
        if (!Editor(out var current, out var currentAddon) || current != s || current->CharaView != v) return false;
        c = v->GetCharacter();
        if (c == null) return false;
        ImGui.Separator();
        return DrawFieldControls(v, currentAddon);
    }

    private unsafe bool DrawFieldControls(CharaViewPortrait* v, AddonBannerEditor* a)
    {
        var c = v->GetCharacter();
        if (c == null) return false;
        if (!ImGui.BeginTable("fields", 2)) return false;
        try
        {
            ImGui.TableSetupColumn("label", ImGuiTableColumnFlags.WidthFixed, 150);
            ImGui.TableSetupColumn("value");
            var target = Target(v);
            if (PortraitCamera.TryRead(Position(v), target, out var camera))
            {
                Row("yaw", T("鏡頭水平角 (rad)", "Yaw (rad)", "水平角 (rad)"), camera.Yaw, -MathF.PI, MathF.PI,
                    n => PlaceCamera(v, (camera with { Yaw = n }).Position(target), target));
                Row("pitch", T("鏡頭垂直角 (rad)", "Pitch (rad)", "垂直角 (rad)"), camera.Pitch, -PortraitCamera.PitchLimit, PortraitCamera.PitchLimit,
                    n => PlaceCamera(v, (camera with { Pitch = n }).Position(target), target));
                Row("dist", T("鏡頭距離", "Distance", "距離"), camera.Distance, .5f, 2f,
                    n => PlaceCamera(v, (camera with { Distance = n }).Position(target), target));
            }
            Row("x", T("鏡頭 X", "Camera X", "カメラ X"), v->CameraTarget.X, -65504, 65504, n => Pan(v, n, true), sliderMin: -2f, sliderMax: 2f);
            Row("y", T("鏡頭 Y", "Camera Y", "カメラ Y"), v->CameraTarget.Y, -65504, 65504, n => Pan(v, n, false), sliderMin: -2f, sliderMax: 2f);
            Row("zoom", T("縮放", "Zoom", "ズーム"), v->CameraZoom, 0, 200, n => { v->SetCameraZoom((byte)n); a->CameraZoomSlider->SetValue((int)n); }, true);
            Row("rot", T("旋轉 (°)", "Rotation (°)", "回転 (°)"), v->ImageRotation, -90, 90, n => { v->ImageRotation = (short)n; a->ImageRotation->SetValue((int)n); }, true);
            var h = c->LookAt.BannerHeadDirection;
            var e = c->LookAt.BannerEyeDirection;
            Row("hx", T("頭部 X", "Head X", "顔 X"), h.X, -MathF.PI, MathF.PI, n => v->SetHeadDirection(n, h.Y));
            Row("hy", T("頭部 Y", "Head Y", "顔 Y"), h.Y, -MathF.PI, MathF.PI, n => v->SetHeadDirection(h.X, n));
            Row("ex", T("眼神 X", "Eyes X", "視線 X"), e.X, -MathF.PI, MathF.PI, n => v->SetEyeDirection(n, e.Y));
            Row("ey", T("眼神 Y", "Eyes Y", "視線 Y"), e.Y, -MathF.PI, MathF.PI, n => v->SetEyeDirection(e.X, n));
        }
        finally { ImGui.EndTable(); }
        return true;
    }

    private string AppliedText => T("已套用，可在遊戲內預覽及儲存。", "Applied. Preview and save in game.", "適用しました。ゲーム内で確認して保存できます。");

    private unsafe void Row(string id, string label, float value, float min, float max, Action<float> apply,
        bool integer = false, float? sliderMin = null, float? sliderMax = null)
    {
        ImGui.TableNextRow(); ImGui.TableNextColumn(); ImGui.TextUnformatted(label); ImGui.TableNextColumn();
        ImGui.PushID(id);
        try
        {
            var next = value;
            var step = integer ? 1f : .1f;
            var format = integer ? "%.0f" : "%.3f";
            ImGui.SetNextItemWidth(85);
            var changed = ImGui.DragFloat("##drag", ref next, integer ? 1 : .001f, min, max, format, ImGuiSliderFlags.AlwaysClamp);
            ImGui.SameLine(); ImGui.SetNextItemWidth(85);
            changed |= ImGui.InputFloat("##type", ref next, 0, 0, format, ImGuiInputTextFlags.EnterReturnsTrue);
            ImGui.SameLine();
            ImGui.PushButtonRepeat(true);
            if (ImGui.ArrowButton("less", ImGuiDir.Left)) { next = value - step; changed = true; }
            ImGui.SameLine();
            if (ImGui.ArrowButton("more", ImGuiDir.Right)) { next = value + step; changed = true; }
            ImGui.PopButtonRepeat();
            ImGui.SameLine();
            if (ImGui.SmallButton(T("重設", "Reset", "戻す")) && defaults.TryGetValue(id, out var def)) { next = def; changed = true; }
            ImGui.SameLine();
            var sliderWidth = ImGui.GetContentRegionAvail().X;
            if (sliderWidth >= 48f)
            {
                var sMin = sliderMin ?? min;
                var sMax = sliderMax ?? max;
                var sliderVal = value;
                ImGui.SetNextItemWidth(sliderWidth);
                if (ImGui.SliderFloat("##slider", ref sliderVal, sMin, sMax, "", ImGuiSliderFlags.NoInput | ImGuiSliderFlags.NoRoundToFormat | ImGuiSliderFlags.AlwaysClamp))
                {
                    next = sliderVal;
                    changed = true;
                }
            }
            if (!changed || !float.IsFinite(next) || !Editor(out var s, out _)) return;
            next = NumericControl.Constrain(next, value, min, max, integer);
            if (next == value) return;
            if (gesture != id || !ImGui.IsMouseDown(ImGuiMouseButton.Left))
                Remember(PortraitPreset.FromState(), s->HasDataChanged);
            gesture = id;
            apply(next); s->SetHasChanged(true);
        }
        finally { ImGui.PopID(); }
    }

    private readonly FrameScrub scrub = new();
    private float panelOffset, editorTop;
    private static float PanelHeight() => 4 * ImGui.GetFrameHeight() + 3 * ImGui.GetStyle().ItemSpacing.Y + 4;

    // Keep the same ID and position for the slider even if the native character
    // is unavailable for a frame. Native calls resume only after validation.
    private void DrawPendingPanel()
    {
        ImGui.SetCursorPosY(editorTop + panelOffset);
        bool visible = ImGui.BeginChild("##timelinePanel", new Vector2(0, PanelHeight()), false,
            ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        try { if (visible) PendingSlider(); } finally { ImGui.EndChild(); }
    }
    private void PendingSlider()
    {
        if (scrub.Target is not float target) return;
        ImGui.PushID("timeline");
        try
        {
            var y = ImGui.GetCursorPosY();
            ImGui.TextDisabled(T("更新姿勢中…", "Updating pose…", "ポーズ更新中…"));
            ImGui.SetCursorPosY(y + ImGui.GetFrameHeightWithSpacing());
            ImGui.TextUnformatted($"{target:F3} / {scrub.Total}");
            ImGui.SetCursorPosY(y + 2 * ImGui.GetFrameHeightWithSpacing());
            ImGui.SetNextItemWidth(-1);
            if (ImGui.SliderFloat("##position", ref target, 0, scrub.Total, "", ImGuiSliderFlags.NoRoundToFormat | ImGuiSliderFlags.AlwaysClamp))
                scrub.Retarget(target);
        }
        finally { ImGui.PopID(); }
    }

    private bool PlayButton(bool paused, float size)
    {
        var pos = ImGui.GetCursorScreenPos();
        bool clicked = ImGui.Button("##play", new Vector2(size * 2, size));
        var mid = pos + new Vector2(size, size * .5f);
        var draw = ImGui.GetWindowDrawList();
        draw.AddTriangleFilled(mid + new Vector2(-.16f, -.24f) * size,
            mid + new Vector2(.23f, 0) * size, mid + new Vector2(-.16f, .24f) * size,
            ImGui.GetColorU32(ImGuiCol.Text));
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(paused ? T("播放", "Play", "再生") : T("暫停", "Pause", "一時停止"));
        return clicked;
    }
    private unsafe void DrawTimeline(CharaViewPortrait* v)
    {
        if (!Editor(out var state, out var addon)) return;
        var character = v->GetCharacter();
        if (character == null) return;
        var timeline = character->Timeline.TimelineSequencer.GetSchedulerTimeline(0);
        var time = timeline == null ? float.NaN : v->GetAnimationTime();
        var pose = character->Timeline.BannerTimelineRowId;
        if (scrub.Active && (timeline == null || !float.IsFinite(time) || time < 0))
        {
            PendingSlider(); return;
        }
        var max = scrub.Duration(pose, LastFrame(v));
        if (timeline == null || !float.IsFinite(time) || time < 0)
        {
            ImGui.TextDisabled(T("等待動作載入…", "Loading pose…", "読み込み中…"));
            return;
        }
        var paused = v->IsAnimationPaused();
        var width = ImGui.GetContentRegionAvail().X;
        var origin = ImGui.GetCursorPosX();
        var size = ImGui.GetFrameHeight();
        var next = time;
        var changed = false;
        bool preview = false, commit = false, firstChange = false;
        ImGui.PushID("timeline");
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, size * .48f);
        try
        {
            ImGui.SetCursorPosX(origin + Math.Max(0, (width - size * 4 - 2 * ImGui.GetStyle().ItemSpacing.X) / 2));
            ImGui.PushButtonRepeat(true);
            if (ImGui.ArrowButton("prev", ImGuiDir.Left)) { next = time - 1; changed = true; }
            ImGui.PopButtonRepeat();
            ImGui.SameLine();
            if (PlayButton(paused, size))
            {
                v->ToggleAnimationPlayback(!paused);
                addon->PlayAnimationCheckbox->AtkComponentButton.IsChecked = paused;
                if (!paused) state->SetHasChanged(true);
            }
            ImGui.SameLine();
            ImGui.PushButtonRepeat(true);
            if (ImGui.ArrowButton("next", ImGuiDir.Right)) { next = time + 1; changed = true; }
            ImGui.PopButtonRepeat();
            var total = max > 0 ? $"/ {max}" : "/ —";
            var inputWidth = Math.Max(100, ImGui.CalcTextSize("00000.000").X + 20);
            ImGui.SetCursorPosX(origin + Math.Max(0, (width - inputWidth - ImGui.CalcTextSize(total).X - ImGui.GetStyle().ItemSpacing.X) / 2));
            ImGui.SetNextItemWidth(inputWidth);
            var typed = scrub.Target ?? time;
            if (ImGui.InputFloat("##current", ref typed, 0, 0, "%.3f", ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.AutoSelectAll))
            { next = typed; changed = true; }
            ImGui.SameLine();
            ImGui.TextUnformatted(total);
            var dragged = scrub.Target ?? time;
            ImGui.BeginDisabled(max <= 0);
            ImGui.SetNextItemWidth(-1);
            if (ImGui.SliderFloat("##position", ref dragged, 0, Math.Max(1, max), "", ImGuiSliderFlags.NoRoundToFormat | ImGuiSliderFlags.AlwaysClamp))
            {
                firstChange = !scrub.Active;
                scrub.Move(pose, max, dragged);
                if (scrub.Target is float frame) { next = frame; changed = true; preview = true; }
            }
            if (scrub.Active && (!ImGui.IsItemActive() || ImGui.IsItemDeactivatedAfterEdit()))
            {
                next = scrub.Commit()!.Value;
                commit = true; preview = false; changed = true;
            }
            else if (scrub.Active && !preview && scrub.PreviewDue)
            {
                next = scrub.Target!.Value;
                preview = changed = true;
            }
            ImGui.EndDisabled();
            ImGui.TextDisabled(max <= 0 ? T("總幀數未知，可逐幀移動", "Duration unknown. Step by frame.", "長さ不明・コマ送り可")
                : scrub.Active ? T("左右拖動即時預覽", "Drag to preview", "ドラッグでプレビュー")
                : T("輸入幀數後按 Enter", "Enter a frame and press Enter", "フレームを入力して Enter"));
            ImGui.SameLine();
            if (ImGui.SmallButton(T("重設", "Reset", "戻す")) && defaults.TryGetValue("time", out var defaultTime)) { next = defaultTime; changed = true; }
        }
        finally { ImGui.PopStyleVar(); ImGui.PopID(); }
        if (!changed || !float.IsFinite(next)) return;
        next = NumericControl.Frame(next, time, max);
        if (firstChange || (!preview && !commit && next != time &&
            (gesture != "time" || !ImGui.IsMouseDown(ImGuiMouseButton.Left))))
            Remember(PortraitPreset.FromState(), state->HasDataChanged);
        gesture = "time";
        var position = timeline->TimelineController.CurrentTimestamp;
        var action = FrameScrub.Plan(preview, position, next, scrub.Sampling);
        switch (action)
        {
            case FrameScrub.Seek.Advance:
                timeline->UpdateBanner(FrameScrub.ForwardDelta(position, next), 0);
                break;
            case FrameScrub.Seek.Sample:
                // On reversal leave the scheduler parked. Only the preview actor's
                // body clip moves; SetPoseTimed runs once when the user releases.
                if (!paused) v->ToggleAnimationPlayback(true);
                if (!PreviewBody(v, position)) return;
                break;
            case FrameScrub.Seek.Absolute:
                if (commit || next != time) v->SetPoseTimed(pose, next);
                break;
            case FrameScrub.Seek.Hold:
                if (!float.IsFinite(position) || position < 0) return;
                break;
        }
        if (preview) scrub.Presented();
        if (action != FrameScrub.Seek.Sample && (!paused || action == FrameScrub.Seek.Absolute))
            v->ToggleAnimationPlayback(true);
        addon->PlayAnimationCheckbox->AtkComponentButton.IsChecked = false;
        if (!state->HasDataChanged) state->SetHasChanged(true);
    }

    private unsafe bool PreviewBody(CharaViewPortrait* view, float position)
    {
        // Resolve the same clip used by LastFrame on each draw, never retain it.
        var character = view->GetCharacter();
        if (character == null) return false;
        var model = (CharacterBase*)character->GameObject.DrawObject;
        if (model == null || model->Skeleton == null) return false;
        var skeleton = model->Skeleton;
        if (skeleton->PartialSkeletonCount == 0 || skeleton->PartialSkeletons == null) return false;
        var body = skeleton->PartialSkeletons[0].GetHavokAnimatedSkeleton(0);
        if (body == null || body->AnimationControls.Length <= 0) return false;
        var primary = body->AnimationControls[0].Value;
        if (primary == null) return false;
        var binding = primary->hkaAnimationControl.Binding.ptr;
        if (binding == null || binding->Animation.ptr == null) return false;
        return scrub.Sample(ref primary->hkaAnimationControl, position, binding->Animation.ptr->Duration);
    }

    private static unsafe int LastFrame(CharaViewPortrait* view)
    {
        var c = view->GetCharacter();
        if (c == null) return 0;
        var timeline = c->Timeline.TimelineSequencer.GetSchedulerTimeline(0);
        if (timeline == null) return 0;
        var model = (CharacterBase*)c->GameObject.DrawObject;
        if (model == null || model->Skeleton == null || model->Skeleton->PartialSkeletonCount == 0 || model->Skeleton->PartialSkeletons == null) return 0;
        var sk = model->Skeleton->PartialSkeletons[0].GetHavokAnimatedSkeleton(0);
        if (sk == null || sk->AnimationControls.Length == 0 || sk->AnimationControls[0].Value == null) return 0;
        var binding = sk->AnimationControls[0].Value->hkaAnimationControl.Binding.ptr;
        if (binding == null || binding->Animation.ptr == null) return 0;
        return FrameScrub.FrameCount(binding->Animation.ptr->Duration);
    }

    private unsafe void Guides()
    {
        if (!Editor(out _, out var addon)) return;
        var panel = addon->GetNodeById(107); var preview = addon->GetNodeById(130);
        if (panel == null || preview == null) return;
        var scale = addon->Scale;
        var p = new Vector2(addon->X + panel->X * scale, addon->Y + panel->Y * scale);
        var size = new Vector2(preview->GetWidth() * scale, preview->GetHeight() * scale);
        var draw = ImGui.GetBackgroundDrawList();
        for (var i = 1; i <= 2; i++)
        {
            var x = size.X * i / 3; var y = size.Y * i / 3;
            draw.AddLine(p + new Vector2(x, 0), p + new Vector2(x, size.Y), 0x99ffffff);
            draw.AddLine(p + new Vector2(0, y), p + new Vector2(size.X, y), 0x99ffffff);
        }
    }
}
