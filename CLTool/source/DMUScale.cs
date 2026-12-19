using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Runtime.Versioning;
using Dalamud.Bindings.ImGui;
using Dalamud.Configuration;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.Command;
using Dalamud.Hooking;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;

[assembly: SupportedOSPlatform("windows7.0")]

namespace DMUScale;

public static class Effects
{
    public static readonly (string Name, int DelayMs, uint[] Actions, int Bit)[] Groups =
    {
        ("P1 波動炮", 600, new uint[] { 47784u }, 0),
        ("P1 冰／雷", 800, new uint[] { 47768u, 47774u, 47775u, 47777u }, 1),
        ("P2 光之波動（塔）", 0, new uint[] { 47806u }, 2),
        ("P2 遺棄末世", 2500, new uint[] { 47804u }, 3),
        ("P2 XX終結（超級跳）", 0, new uint[] { 47830u, 47831u, 47832u, 47833u }, 4),
        ("P3 深層痛楚", 1000, new uint[] { 47858u }, 5),
        ("P3 地震", 2500, new uint[] { 50546u }, 7),
        ("P4 火月環", 1000, new uint[] { 47907u }, 8),
        ("P4 海嘯／烈焰", 1500, new uint[] { 47904u, 47905u }, 9),
        ("P5 洪水（直條）", 800, new uint[] { 49769u }, 10),
        ("P5 混沌洪水（分攤）", 0, new uint[] { 47951u }, 11),
        ("P5 軟狂暴", 1000, new uint[] { 47925u, 47926u }, 12),
    };

    // Bit positions 0..5 and 7..12 preserved for backward compatibility with existing saved Mask configs.
    public const int All = 8127;

    internal static uint RingColor(uint rgb, float transparency)
    {
        float clamped = float.IsFinite(transparency) ? Math.Clamp(transparency, 0f, 100f) : 0f;
        uint alpha = (uint)MathF.Round(255f * (1f - clamped / 100f));
        return (rgb & 0xFFFFFFu) | (alpha << 24);
    }

    public static int Lookup(uint action)
    {
        for (int i = 0; i < Groups.Length; i++)
        {
            if (Array.IndexOf(Groups[i].Actions, action) >= 0)
            {
                return i;
            }
        }
        return -1;
    }

    public static bool Allow(int mask, int i)
    {
        return i >= 0 && i < Groups.Length && (mask & (1 << Groups[i].Bit)) != 0;
    }
}

[Serializable]
public sealed class Settings : IPluginConfiguration
{
    public bool Enabled = true;
    public bool Boss = true;
    public bool Clone = true;
    public bool Pair = true;
    public bool Holes = false;
    public bool Timed = true;
    public bool Ring = true;
    public bool Red = true;
    public bool ClearEffects;
    public float HoleFillTransparency = 68.62745f;
    public float HoleEdgeTransparency;
    public int Mask = Effects.All;
    public bool Practice = true;
    public bool XmlSizes = true;
    public int Percent = 100;
    public int BossPercent = 150;
    public int ClonePercent = 150;
    public int ChaosPercent = 125;
    public int ExdeathPercent = 125;
    public int Version { get; set; } = 1;
}

public sealed class Plugin : IDalamudPlugin, IDisposable
{
    private readonly record struct Key(ulong ObjectId, uint BaseId, nint Address, nint Draw);
    private readonly record struct Change(Vector3 Original, Vector3 Applied);
    private readonly record struct Entry(uint Id, nint Address, uint Base, int Group, double Due);

    private readonly IDalamudPluginInterface pi;
    private readonly IClientState client;
    private readonly IObjectTable objects;
    private readonly ICommandManager commands;
    private readonly IFramework framework;
    private readonly Settings cfg;
    private readonly IGameGui gui;

    private readonly LocalAuthorization authorization;
    private readonly IGameInteropProvider interop;
    private readonly IPluginLog log;
    private bool active;
    private string password = "";
    private string message = "";
    private System.Threading.Tasks.Task<string>? verification;
    private bool show;
    private bool loaded;
    private uint clockAction;
    private ulong clockActor;
    private int matched;
    private int simulated;
    private double nextCheck;
    private double started = double.NegativeInfinity;

    private const string Cmd = "/dmuscale";

    private readonly Dictionary<Key, Change> changed = new();
    private readonly HashSet<Key> seen = new();
    private readonly List<Key> expired = new();

    private Hook<ActionEffectHandler.Delegates.Receive>? hook;
    private readonly ConcurrentQueue<Entry> incoming = new();
    private readonly List<Entry> pending = new();
    private readonly List<Vector3> holes = new();

    private uint lastZone;
    private volatile int modes;
    private int redraws;
    private int practiceRedraws;

    private static double Now => (double)Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    public unsafe Plugin(
        IDalamudPluginInterface pi,
        IClientState client,
        IObjectTable objects,
        ICommandManager commands,
        IFramework framework,
        IGameGui gui,
        IGameInteropProvider interop,
        IPluginLog log)
    {
        this.pi = pi;
        this.client = client;
        this.objects = objects;
        this.commands = commands;
        this.framework = framework;
        this.gui = gui;
        cfg = (pi.GetPluginConfig() as Settings) ?? new Settings();
        cfg.Holes = false;
        cfg.Mask &= Effects.All;

        this.interop = interop;
        this.log = log;
        authorization = new LocalAuthorization(pi.GetPluginConfigDirectory());
        if (authorization.IsRemembered()) Activate();
        else show = true;

        commands.AddHandler(Cmd, new CommandInfo(Handle)
        {
            HelpMessage = "CL Tools  /dmuscale on | off | test"
        });
        pi.UiBuilder.Draw += Draw;
        pi.UiBuilder.OpenConfigUi += Open;
    }

    private unsafe void Activate()
    {
        if (active) return;
        try
        {
            hook = interop.HookFromAddress<ActionEffectHandler.Delegates.Receive>(
                ActionEffectHandler.Addresses.Receive.Value,
                Receive);
            hook.Enable();
        }
        catch (Exception exception)
        {
            hook?.Dispose();
            hook = null;
            log.Error(exception, "CL Tools effect listener unavailable");
        }

        framework.Update += Update;
        active = true;
    }

    private void Open()
    {
        show = true;
    }

    private void Handle(string cmd, string args)
    {
        if (!active) { Open(); return; }
        string text = args.Trim().ToLowerInvariant();
        if (text == "test")
        {
            show = true;
            return;
        }
        if (text == "off")
        {
            cfg.Enabled = false;
            pi.SavePluginConfig(cfg);
            return;
        }
        if (text == "on")
        {
            cfg.Enabled = true;
            pi.SavePluginConfig(cfg);
            return;
        }
        show = !show;
    }

    private void DrawAuthorization()
    {
        if (verification is { IsCompleted: true })
        {
            try { message = verification.GetAwaiter().GetResult(); }
            catch (Exception) { message = "未能保存授權，請檢查設定目錄是否可寫入，再試一次。"; }
            verification = null;
            if (message.Length == 0)
            {
                show = false;
                Activate();
                return;
            }
        }
        if (!show) return;
        bool visible = ImGui.Begin("CL Tools — Authorization", ref show, ImGuiWindowFlags.AlwaysAutoResize);
        try
        {
            if (!visible) return;
            ImGui.TextColored(new Vector4(0.93f, 0.73f, 0.96f, 1f), "首次解鎖後，此 Windows 使用者會自動記住授權。");
            ImGui.BeginDisabled(verification != null);
            bool enter = ImGui.InputText("Password", ref password, 256, ImGuiInputTextFlags.EnterReturnsTrue);
            bool unlock = ImGui.Button("Unlock");
            ImGui.EndDisabled();
            if ((enter || unlock) && verification == null)
            {
                string submitted = password;
                password = "";
                message = "驗證中…";
                verification = System.Threading.Tasks.Task.Run(() => authorization.Unlock(submitted));
            }
            if (message.Length != 0) ImGui.TextUnformatted(message);
        }
        finally { ImGui.End(); }
    }

    private void Draw()
    {
        if (!active)
        {
            DrawAuthorization();
            return;
        }
        DrawHoles();
        if (!show)
        {
            return;
        }

        ImGui.SetNextWindowSize(new Vector2(540f, 650f), ImGuiCond.FirstUseEver);
        bool open = ImGui.Begin("CL Tools", ref show);
        try
        {
            if (!open)
            {
                return;
            }

            ImGui.Text($"CL Tools 1.9.0 · ChrisLeon · 地圖 {client.TerritoryType}");
            ImGui.Text($"偵測到 {matched} · 已調整 {changed.Count} · 練習模型 {simulated}");
            ImGui.Text(!loaded
                ? "AnoMech 未載入"
                : !cfg.Practice
                    ? "AnoMech 支援已關閉"
                    : simulated > 0
                        ? "AnoMech · 絕妖星練習中"
                        : "AnoMech · 等待絕妖星模型");

            bool dirty = ImGui.Checkbox("啟用 CL Tools", ref cfg.Enabled);
            dirty |= ImGui.Checkbox("支援 AnoMech 練習（縮放、黑洞圈、清除特效）", ref cfg.Practice);

            ImGui.Separator();
            ImGui.Text("P2 · 100% = ACT 原值");
            dirty |= ImGui.Checkbox("本體", ref cfg.Boss);
            ImGui.SameLine();
            ImGui.BeginDisabled(!cfg.Boss);
            dirty |= ImGui.SliderInt("本體 (%)", ref cfg.BossPercent, 25, 250);
            ImGui.EndDisabled();

            dirty |= ImGui.Checkbox("分身", ref cfg.Clone);
            ImGui.SameLine();
            ImGui.BeginDisabled(!cfg.Clone);
            dirty |= ImGui.SliderInt("分身 (%)", ref cfg.ClonePercent, 25, 250);
            ImGui.EndDisabled();

            cfg.BossPercent = Math.Clamp(cfg.BossPercent, 25, 250);
            cfg.ClonePercent = Math.Clamp(cfg.ClonePercent, 25, 250);

            if (ImGui.Button("P2 放大預設 150%"))
            {
                cfg.BossPercent = cfg.ClonePercent = Rules.DefaultP2Percent;
                dirty = true;
            }
            ImGui.SameLine();
            if (ImGui.Button("P2 ACT 原值 100%"))
            {
                cfg.BossPercent = cfg.ClonePercent = 100;
                dirty = true;
            }

            ImGui.Separator();
            dirty |= ImGui.Checkbox("P3 雙王縮放 · DMU / AnoMech", ref cfg.Pair);
            ImGui.BeginDisabled(!cfg.Pair);
            ImGui.Text("雙王獨立調整 · 100% = ACT 原值");
            dirty |= ImGui.SliderInt("Chaos (%)", ref cfg.ChaosPercent, 25, 250);
            dirty |= ImGui.SliderInt("Exdeath (%)", ref cfg.ExdeathPercent, 25, 250);
            cfg.ChaosPercent = Math.Clamp(cfg.ChaosPercent, 25, 250);
            cfg.ExdeathPercent = Math.Clamp(cfg.ExdeathPercent, 25, 250);

            if (ImGui.Button("雙王放大預設 125%"))
            {
                cfg.ChaosPercent = cfg.ExdeathPercent = Rules.DefaultBossPercent;
                dirty = true;
            }
            ImGui.SameLine();
            if (ImGui.Button("雙王 ACT 原值 100%"))
            {
                cfg.ChaosPercent = cfg.ExdeathPercent = 100;
                dirty = true;
            }
            ImGui.EndDisabled();

            ImGui.Separator();
            double elapsed = Now - started;
            if (elapsed >= 0.0 && elapsed < 10.0)
            {
                string phaseText = elapsed < 3.7 ? "等待" : Rules.Timeline(elapsed).ToString("F2");
                ImGui.Text($"本色出演的我 · {clockAction:X} · {elapsed:F1}s · {phaseText}");
            }
            else
            {
                ImGui.Text("本色出演的我 · 等待讀條");
            }

            ImGui.Separator();
            dirty |= ImGui.Checkbox("本色出演的我 · 20 → 4 → 20", ref cfg.Timed);
            dirty |= ImGui.Checkbox("黑洞使用 ACT 原值", ref cfg.XmlSizes);
            ImGui.BeginDisabled(cfg.XmlSizes);
            ImGui.Text("自訂黑洞比例 (%)");
            dirty |= ImGui.SliderInt("##ratio", ref cfg.Percent, 25, 100);
            ImGui.EndDisabled();

            dirty |= EffectOptions();

            if (ImGui.Button("縮放套用 ACT 預設"))
            {
                cfg.Boss = cfg.Clone = cfg.Pair = cfg.Timed = true;
                cfg.Holes = false;
                cfg.XmlSizes = cfg.Enabled = cfg.Practice = true;
                cfg.Percent = cfg.BossPercent = cfg.ClonePercent = cfg.ChaosPercent = cfg.ExdeathPercent = 100;
                dirty = true;
            }
            ImGui.SameLine();
            if (ImGui.Button("停用並還原"))
            {
                cfg.Enabled = false;
                dirty = true;
            }

            if (dirty)
            {
                pi.SavePluginConfig(cfg);
            }
        }
        finally
        {
            ImGui.End();
        }
    }

    private void Update(IFramework f)
    {
        if (Now >= nextCheck)
        {
            loaded = pi.InstalledPlugins.Any(x =>
                x.IsLoaded && string.Equals(x.InternalName, "AnoMech", StringComparison.OrdinalIgnoreCase));
            nextCheck = Now + 1.0;
        }
        Tick(cfg.Enabled && client.IsLoggedIn && (client.TerritoryType == 1363 || loaded));
    }

    private unsafe void Tick(bool active)
    {
        matched = simulated = 0;
        holes.Clear();
        ProcessEffects(active);

        if (!active)
        {
            ClearClock();
            if (changed.Count == 0)
            {
                return;
            }
        }

        double now = Now;
        uint territoryType = client.TerritoryType;

        if (active && cfg.Timed)
        {
            ulong actorId = 0uL;
            uint actionId = 0u;
            double castStart = 0.0;

            foreach (IGameObject obj in objects)
            {
                if (obj is not IBattleNpc battleNpc ||
                    !Rules.Accept(Rules.Modes(territoryType, loaded, cfg.Practice), battleNpc.EntityId))
                {
                    continue;
                }

                if (battleNpc.BaseId == 19504)
                {
                    actorId = battleNpc.GameObjectId;
                }

                if (battleNpc.IsCasting && actionId != 47854)
                {
                    uint castActionId = battleNpc.CastActionId;
                    double offset = Rules.CastOffset(castActionId, battleNpc.BaseId);
                    if (double.IsFinite(offset) && float.IsFinite(battleNpc.CurrentCastTime))
                    {
                        actionId = castActionId;
                        castStart = now - Math.Clamp(battleNpc.CurrentCastTime, 0f, 10f) + offset;
                    }
                }
            }

            if (actorId == 0uL || clockActor != actorId)
            {
                ClearClock();
            }

            if (actorId != 0uL && actionId != 0u &&
                (now - started >= 10.0 || (actionId == 47854 && clockAction != 47854)))
            {
                clockActor = actorId;
                clockAction = actionId;
                started = castStart;
            }
        }
        else
        {
            ClearClock();
        }

        seen.Clear();
        foreach (IGameObject current in objects)
        {
            if (current is not IBattleNpc || !Rules.Supported(current.BaseId))
            {
                continue;
            }

            bool isSim = loaded && Rules.SimId(current.EntityId);
            bool isEligible = active && Rules.Eligible(territoryType, current.BaseId, current.EntityId, loaded, cfg.Practice);
            if (!isEligible && changed.Count == 0 && !isSim)
            {
                continue;
            }

            if (isEligible && cfg.Ring && current.BaseId == 19512)
            {
                holes.Add(current.Position);
            }

            GameObject* address = (GameObject*)current.Address;
            if (address == null || address->BaseId != current.BaseId || address->DrawObject == null)
            {
                continue;
            }

            FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object* drawObject =
                (FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object*)address->DrawObject;

            if (isEligible && isSim)
            {
                simulated++;
            }
            if (isEligible)
            {
                matched++;
            }

            Key key = new(current.GameObjectId, current.BaseId, current.Address, (nint)drawObject);
            Vector3 scale = drawObject->Scale;
            bool wasApplied = changed.TryGetValue(key, out Change prev) && Same(scale, prev.Applied);
            Vector3 original = wasApplied ? prev.Original : scale;
            Vector3 position = current.Position;

            float limit = (isEligible && (current.BaseId != 19504 || current.GameObjectId == clockActor))
                ? Rules.Limit(
                    current.BaseId,
                    cfg.Boss,
                    cfg.Clone,
                    cfg.Pair,
                    false,
                    cfg.Timed,
                    position.X,
                    position.Z,
                    now - started)
                : 0f;

            float target = Rules.Target(
                current.BaseId,
                limit,
                cfg.XmlSizes,
                cfg.Percent,
                cfg.ChaosPercent,
                cfg.ExdeathPercent,
                cfg.BossPercent,
                cfg.ClonePercent);

            if (!(target > 0f) || !(original.X > 0f) || !(original.Y > 0f) || !(original.Z > 0f) ||
                !float.IsFinite(original.X + original.Y + original.Z))
            {
                if (wasApplied)
                {
                    Apply(drawObject, original);
                }
                continue;
            }

            Vector3 desired = original;
            float ratio = target / original.X;
            desired.X = target;
            desired.Y *= ratio;
            desired.Z *= ratio;

            if (Same(original, desired))
            {
                if (wasApplied)
                {
                    Apply(drawObject, original);
                }
                continue;
            }

            if (!Same(scale, desired))
            {
                Apply(drawObject, desired);
            }

            changed[key] = new Change(original, desired);
            seen.Add(key);
        }

        expired.Clear();
        foreach (Key key in changed.Keys)
        {
            if (!seen.Contains(key))
            {
                expired.Add(key);
            }
        }
        foreach (Key key in expired)
        {
            changed.Remove(key);
        }
    }

    private void ClearClock()
    {
        clockActor = 0uL;
        clockAction = 0u;
        started = double.NegativeInfinity;
    }

    private static bool Same(Vector3 a, Vector3 b)
    {
        return a.X == b.X && a.Y == b.Y && a.Z == b.Z;
    }

    private static unsafe void Apply(FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object* draw, Vector3 value)
    {
        draw->Scale = value;
        draw->IsTransformChanged = true;
    }

    public void Dispose()
    {
        modes = 0;
        hook?.Dispose();
        framework.Update -= Update;
        pi.UiBuilder.Draw -= Draw;
        pi.UiBuilder.OpenConfigUi -= Open;
        commands.RemoveHandler(Cmd);

        if (!active) return;
        if (framework.IsInFrameworkUpdateThread)
        {
            Tick(active: false);
        }
        else if (changed.Count != 0)
        {
            framework.RunOnFrameworkThread(() => Tick(active: false));
        }
    }

    private unsafe void Receive(
        uint id,
        Character* source,
        Vector3* pos,
        ActionEffectHandler.Header* header,
        ActionEffectHandler.TargetEffects* targets,
        GameObjectId* ids)
    {
        if (source != null && header != null && Rules.Accept(modes, id))
        {
            int groupIndex = Effects.Lookup(header->ActionId);
            if (groupIndex >= 0 && incoming.Count < 256)
            {
                incoming.Enqueue(new Entry(
                    id,
                    (nint)source,
                    ((GameObject*)source)->BaseId,
                    groupIndex,
                    Now + Effects.Groups[groupIndex].DelayMs * 0.001));
            }
        }
        hook!.Original(id, source, pos, header, targets, ids);
    }

    private unsafe void ProcessEffects(bool active)
    {
        uint territoryType = client.TerritoryType;
        int currentModes = (active && cfg.ClearEffects && hook != null)
            ? Rules.Modes(territoryType, loaded, cfg.Practice)
            : 0;

        if (currentModes != modes || lastZone != territoryType)
        {
            modes = 0;
            incoming.Clear();
            pending.Clear();
            modes = currentModes;
        }
        lastZone = territoryType;

        if (currentModes == 0)
        {
            return;
        }

        while (incoming.TryDequeue(out Entry item))
        {
            if (Rules.Accept(currentModes, item.Id) &&
                Effects.Allow(cfg.Mask, item.Group) &&
                pending.Count < 512 &&
                !pending.Exists(entry =>
                    entry.Id == item.Id &&
                    entry.Group == item.Group &&
                    Math.Abs(entry.Due - item.Due) < 0.08))
            {
                pending.Add(item);
            }
        }

        double now = Now;
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            Entry p = pending[i];
            if (!Rules.Accept(currentModes, p.Id) || !Effects.Allow(cfg.Mask, p.Group))
            {
                pending.RemoveAt(i);
            }
            else if (now < p.Due)
            {
                if (Rules.SimId(p.Id) && FindActor(p) == null)
                {
                    pending.RemoveAt(i);
                }
            }
            else
            {
                pending.RemoveAt(i);
                if (now - p.Due <= 0.5)
                {
                    IBattleNpc? battleNpc = FindActor(p);
                    if (battleNpc != null)
                    {
                        GameObject* address = (GameObject*)battleNpc.Address;
                        if (address != null && address->EntityId == p.Id && address->DrawObject != null)
                        {
                            address->DisableDraw();
                            address->EnableDraw();
                            if (Rules.SimId(p.Id))
                            {
                                practiceRedraws++;
                            }
                            else
                            {
                                redraws++;
                            }
                        }
                    }
                }
            }
        }
    }

    private IBattleNpc? FindActor(Entry p)
    {
        IBattleNpc? battleNpc = objects.SearchByEntityId(p.Id) as IBattleNpc;
        if (battleNpc == null && Rules.SimId(p.Id))
        {
            foreach (IGameObject obj in objects)
            {
                if (obj is IBattleNpc candidate && candidate.EntityId == p.Id)
                {
                    battleNpc = candidate;
                    break;
                }
            }
        }

        if (battleNpc == null || battleNpc.Address != p.Address || battleNpc.BaseId != p.Base)
        {
            return null;
        }
        return battleNpc;
    }

    private unsafe void DrawHoles()
    {
        if (!cfg.Enabled || !cfg.Ring || holes.Count == 0 || !client.IsLoggedIn || lastZone != client.TerritoryType)
        {
            return;
        }

        ImDrawListPtr drawList = ImGui.GetBackgroundDrawList();
        Span<Vector2> pts = stackalloc Vector2[64];
        uint rgb = cfg.Red ? 0x4040FFu : 0xFFB040u;
        uint fillColor = Effects.RingColor(rgb, cfg.HoleFillTransparency);
        uint edgeColor = Effects.RingColor(rgb, cfg.HoleEdgeTransparency);

        if ((fillColor >> 24) == 0 && (edgeColor >> 24) == 0)
        {
            return;
        }

        foreach (Vector3 center in holes)
        {
            bool allOnScreen = true;
            for (int i = 0; i < 64; i++)
            {
                float angle = MathF.PI * 2f * i / 64f;
                if (!gui.WorldToScreen(
                        center + new Vector3(2f * MathF.Cos(angle), 0.03f, 2f * MathF.Sin(angle)),
                        out Vector2 screenPos,
                        out _))
                {
                    allOnScreen = false;
                    break;
                }
                pts[i] = screenPos;
            }

            if (!allOnScreen)
            {
                continue;
            }

            if ((fillColor >> 24) != 0 &&
                gui.WorldToScreen(center + new Vector3(0f, 0.03f, 0f), out Vector2 centerScreen, out _))
            {
                for (int j = 0; j < 64; j++)
                {
                    drawList.AddTriangleFilled(centerScreen, pts[j], pts[(j + 1) % 64], fillColor);
                }
            }

            if ((edgeColor >> 24) != 0)
            {
                for (int k = 0; k < 64; k++)
                {
                    drawList.AddLine(pts[k], pts[(k + 1) % 64], edgeColor, 3f);
                }
            }
        }
    }

    private bool EffectOptions()
    {
        bool dirty = ImGui.Checkbox("P3 黑洞危險圈 · 半徑 2m", ref cfg.Ring);
        ImGui.SameLine();
        dirty |= ImGui.Checkbox("紅色（取消為藍色）", ref cfg.Red);

        ImGui.BeginDisabled(!cfg.Ring);
        dirty |= ImGui.SliderFloat("黑洞填色透明度", ref cfg.HoleFillTransparency, 0f, 100f, "%.0f%%", ImGuiSliderFlags.AlwaysClamp);
        dirty |= ImGui.SliderFloat("黑洞外框透明度", ref cfg.HoleEdgeTransparency, 0f, 100f, "%.0f%%", ImGuiSliderFlags.AlwaysClamp);
        ImGui.EndDisabled();

        ImGui.Separator();
        ImGui.Text("清除特效 · DMU / AnoMech · 請勿與 ACT 重複開啟");
        if (hook == null)
        {
            ImGui.Text("無法載入清除功能，請查看日誌");
            return dirty;
        }

        dirty |= ImGui.Checkbox("啟用清除特效", ref cfg.ClearEffects);
        ImGui.SameLine();
        ImGui.Text($"重繪次數 · DMU {redraws} / AnoMech {practiceRedraws}");

        if (ImGui.Button("選取全部 12 組"))
        {
            cfg.Mask = Effects.All;
            dirty = true;
        }
        ImGui.SameLine();
        if (ImGui.Button("全不選"))
        {
            cfg.Mask = 0;
            dirty = true;
        }

        for (int i = 0; i < Effects.Groups.Length; i++)
        {
            var group = Effects.Groups[i];
            int bit = 1 << group.Bit;
            bool checkedState = (cfg.Mask & bit) != 0;
            if (ImGui.Checkbox($"{group.Name} · {group.DelayMs} ms", ref checkedState))
            {
                cfg.Mask ^= bit;
                dirty = true;
            }
        }

        return dirty;
    }
}

public static class Rules
{
    public const int Live = 1;
    public const int Practice = 2;
    public const int DefaultP2Percent = 150;
    public const int DefaultBossPercent = 125;

    public static bool SimId(uint entityId)
    {
        return entityId >= 1073806848u && entityId < 1073807104u;
    }

    public static int Modes(uint zone, bool loaded, bool practice)
    {
        return ((zone == 1363u) ? Live : 0) | ((loaded && practice) ? Practice : 0);
    }

    public static bool Accept(int modes, uint id)
    {
        return (id >> 28) == 4u && (modes & (!SimId(id) ? Live : Practice)) != 0;
    }

    public static bool Supported(uint id)
    {
        return id switch
        {
            19504u or 19506u or 19508u or 19509u or 19512u or 19513u => true,
            _ => false,
        };
    }

    public static bool Eligible(uint territory, uint id, uint entity, bool loaded, bool enabled)
    {
        return Supported(id) && Accept(Modes(territory, loaded, enabled), entity);
    }

    public static double CastOffset(uint action, uint id)
    {
        return action switch
        {
            47854u => 0.0,
            47852u when id == 19504u => 0.04,
            47853u when id == 19504u => 0.09,
            _ => double.NaN,
        };
    }

    public static float Target(uint id, float target, bool xml, int percent, int chaos, int exdeath, int boss, int clone)
    {
        return id switch
        {
            19506u => target * Math.Clamp(boss, 25, 250) / 100f,
            19513u => target * Math.Clamp(clone, 25, 250) / 100f,
            19508u => target * Math.Clamp(chaos, 25, 250) / 100f,
            19509u => target * Math.Clamp(exdeath, 25, 250) / 100f,
            _ => FixedOrTimed(id, target, xml, percent),
        };
    }

    public static float FixedOrTimed(uint id, float target, bool xml, int percent)
    {
        if (!xml && id != 19504u)
        {
            return target * (Math.Clamp(percent, 25, 100) * 0.01f);
        }
        return target;
    }

    public static float Limit(uint id, bool p2, bool clone, bool p3, bool holes, bool timed, float x, float z, double t)
    {
        switch (id)
        {
            case 19506u:
                if (p2) return 2f;
                break;
            case 19513u:
                if (clone) return 1f;
                break;
            case 19508u:
                if (p3) return 0.4f;
                break;
            case 19509u:
                if (p3) return 1.8f;
                break;
            case 19512u:
                if (holes && (x - 100f) * (x - 100f) + (z - 100f) * (z - 100f) < 256f) return 0.3f;
                break;
            case 19504u:
                if (timed) return Timeline(t);
                break;
        }
        return 0f;
    }

    public static float Timeline(double t)
    {
        if (t < 3.7 || t >= 10.0) return 0f;
        if (t < 4.2) return 20f;
        if (t < 5.2) return (float)(20.0 - 16.0 * (t - 4.2));
        if (t < 8.5) return 4f;
        if (t < 9.5) return (float)(4.0 + 16.0 * (t - 8.5));
        return 20f;
    }
}
