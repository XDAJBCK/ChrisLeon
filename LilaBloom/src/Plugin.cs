using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Configuration;
using Dalamud.Game.Command;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Hooking;
using Dalamud.Interface.Utility;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Network;

namespace VoteNote;
[Serializable]
public class Options : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool Overlay = true, Echo = true;
    public int X = 6, Y;
}

public sealed unsafe class Plugin : IDalamudPlugin
{
    readonly IDalamudPluginInterface pi;
    readonly ICommandManager commands;
    readonly IPartyList party;
    readonly IFramework framework;
    readonly IChatGui chat;
    readonly IGameGui gui;
    readonly IClientState client;
    readonly IPluginLog log;
    readonly Options settings;
    readonly Hook<PacketDispatcher.Delegates.OnReceivePacket> receiver;
    readonly List<string> recent = new();
    bool open, seen;
    volatile bool stopped;
    long started, preview;
    uint last;
    string? active;
    public Plugin(IDalamudPluginInterface pi, ICommandManager commands, IPartyList party,
        IFramework framework, IChatGui chat, IGameGui gui, IClientState client,
        IPluginLog log, IGameInteropProvider interop)
    {
        this.pi=pi; this.commands=commands; this.party=party; this.framework=framework;
        this.chat=chat; this.gui=gui; this.client=client; this.log=log;
        settings=pi.GetPluginConfig() as Options ?? new();
        receiver=interop.HookFromAddress<PacketDispatcher.Delegates.OnReceivePacket>(
            (nint)PacketDispatcher.StaticVirtualTablePointer->OnReceivePacket, Receive);
        if (!commands.AddHandler("/vnote",new CommandInfo((_,_)=>Toggle()){HelpMessage="放棄副本投票記錄與設定"}))
        {
            receiver.Dispose();
            throw new InvalidOperationException("/vnote already registered");
        }
        try {
            pi.UiBuilder.Draw+=Draw;
            pi.UiBuilder.OpenMainUi+=Toggle;
            pi.UiBuilder.OpenConfigUi+=Toggle;
            framework.Update+=Update;
            receiver.Enable();
        } catch { Dispose(); throw; }
    }

    public void Dispose()
    {
        stopped=true;
        receiver.Dispose();
        framework.Update-=Update;
        commands.RemoveHandler("/vnote");
        pi.UiBuilder.Draw-=Draw;
        pi.UiBuilder.OpenMainUi-=Toggle;
        pi.UiBuilder.OpenConfigUi-=Toggle;
    }

    void Toggle()=>open=!open;

    void Receive(PacketDispatcher* dispatcher,uint target,nint packet)
    {
        try {
            if (!stopped && packet!=0 && Dalamud.SafeMemory.ReadBytes(packet,36,out var bytes)
                && Parse(bytes) is uint id)
                framework.RunOnFrameworkThread(()=>Record(id));
        } catch(Exception ex) { log.Error(ex,"Lila Bloom read failed"); }
        receiver.Original(dispatcher,target,packet);
    }

    // DirectorUpdate fields documented by kuchris/XIVoteck, release 0.1.0.0.
    internal static uint? Parse(ReadOnlySpan<byte> b)
    {
        if (b.Length<36 || BitConverter.ToUInt16(b[16..])!=109 ||
            BitConverter.ToUInt32(b[24..])!=0x40000008 || BitConverter.ToUInt32(b[28..])!=1)
            return null;
        uint id=BitConverter.ToUInt32(b[32..]);
        return id==0 || id==0xe0000000 ? null : id;
    }

    void Record(uint id)
    {
        long now=Environment.TickCount64;
        if (stopped || !client.IsLoggedIn || (last==id && now-started<3000)) return;
        foreach (var member in party)
        {
            if (member.EntityId!=id) continue;
            var name=member.Name.TextValue;
            if (string.IsNullOrWhiteSpace(name)) return;
            var world=member.World.ValueNullable?.Name.ExtractText();
            var suffix=string.IsNullOrEmpty(world) ? "" : " @ "+world;
            started=now; last=id; seen=false; active=name+suffix; preview=0;
            recent.Insert(0,$"{DateTime.Now:HH:mm:ss}    {active}");
            if (recent.Count>20) recent.RemoveAt(20);
            if (settings.Echo)
            {
                var line=new SeStringBuilder().AddText("[放棄副本] 發起人　");
                if (member.World.RowId>0) line.Add(new PlayerPayload(name,member.World.RowId));
                else line.AddText(name);
                chat.Print(new XivChatEntry{Type=XivChatType.Echo,Message=line.AddText(suffix).Build()});
            }
            return;
        }
    }

    void Clear() { recent.Clear(); active=null; last=0; preview=0; }
    void Update(IFramework _)
    {
        if (!client.IsLoggedIn && recent.Count>0) Clear();
    }
    static readonly Vector4 Pink = new(1f,.72f,.87f,1f);
    static readonly Vector4 Lavender = new(.84f,.74f,1f,1f);
    static readonly (ImGuiCol Key, Vector4 Value)[] Palette =
    {
        (ImGuiCol.WindowBg, new(.105f,.065f,.16f,.98f)),
        (ImGuiCol.Border, new(.67f,.44f,.83f,.85f)),
        (ImGuiCol.TitleBg, new(.26f,.14f,.36f,1)),
        (ImGuiCol.TitleBgActive, new(.38f,.19f,.49f,1)),
        (ImGuiCol.TitleBgCollapsed, new(.26f,.14f,.36f,1)),
        (ImGuiCol.Text, new(.99f,.94f,1,1)),
        (ImGuiCol.TextDisabled, Lavender),
        (ImGuiCol.FrameBg, new(.24f,.15f,.34f,1)),
        (ImGuiCol.FrameBgHovered, new(.37f,.22f,.48f,1)),
        (ImGuiCol.FrameBgActive, new(.43f,.21f,.45f,1)),
        (ImGuiCol.Button, new(.36f,.19f,.49f,1)),
        (ImGuiCol.ButtonHovered, new(.52f,.23f,.49f,1)),
        (ImGuiCol.ButtonActive, new(.44f,.16f,.39f,1)),
        (ImGuiCol.Separator, new(.56f,.35f,.68f,.75f)),
        (ImGuiCol.CheckMark, Pink),
        (ImGuiCol.SliderGrab, Pink),
        (ImGuiCol.SliderGrabActive, new(1,.52f,.76f,1))
    };

    void Draw()
    {
        if(!open && active==null && preview<=Environment.TickCount64) return;
        foreach(var (key,color) in Palette) ImGui.PushStyleColor(key,color);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding,12f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding,6f);
        ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding,6f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding,new Vector2(16,13));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing,new Vector2(10,8));
        try { DrawContent(); }
        finally
        {
            ImGui.PopStyleVar(5);
            ImGui.PopStyleColor(Palette.Length);
        }
    }
    void DrawContent()
    {
        if(open)
        {
            if(ImGui.Begin("Lila Bloom  |  放棄副本###VN",ref open,ImGuiWindowFlags.AlwaysAutoResize))
            {
                ImGui.TextColored(Pink,"提示設定");
                bool changed=ImGui.Checkbox("投票視窗旁顯示發起人",ref settings.Overlay);
                changed|=ImGui.Checkbox("私人 Echo 提示",ref settings.Echo);
                ImGui.SetNextItemWidth(ImGui.GetFontSize()*15);
                changed|=ImGui.SliderInt("左右位置",ref settings.X,-800,800);
                ImGui.SetNextItemWidth(ImGui.GetFontSize()*15);
                changed|=ImGui.SliderInt("上下位置",ref settings.Y,-600,600);
                if(changed) pi.SavePluginConfig(settings);
                if(ImGui.Button("預覽 5 秒")) preview=Environment.TickCount64+5000;
                ImGui.SameLine();
                if(ImGui.Button("清除記錄")) Clear();
                ImGui.Separator();
                ImGui.TextColored(Pink,"投票記錄");
                ImGui.SameLine();
                ImGui.TextDisabled("最近 20 次  /  登出清除");
                if(recent.Count==0) ImGui.TextUnformatted("尚無記錄");
                foreach(string row in recent) ImGui.TextUnformatted(row);
            }
            ImGui.End();
        }
        var now=Environment.TickCount64;
        if(active==null && now>=preview) return;
        var dialog=gui.GetAddonByName("VoteKickReply");
        bool visible=!dialog.IsNull && dialog.IsVisible;
        if(active!=null)
        {
            if(now-started>95000 || (!visible && (seen || now-started>5000))) active=null;
            else seen|=visible;
        }
        bool test=now<preview && !(visible && active!=null);
        if(!test && (!settings.Overlay || !visible || active==null)) return;
        var view=ImGuiHelpers.MainViewport;
        var anchor=visible ? dialog.Position+new Vector2(dialog.ScaledSize.X,0) : view.Size*0.5f;
        ImGui.SetNextWindowPos(view.Pos+anchor+new Vector2(settings.X,settings.Y));
        if(ImGui.Begin("###VoteNoteOverlay",ImGuiWindowFlags.NoDecoration|ImGuiWindowFlags.AlwaysAutoResize|
            ImGuiWindowFlags.NoInputs|ImGuiWindowFlags.NoSavedSettings|ImGuiWindowFlags.NoFocusOnAppearing))
        {
            ImGui.TextColored(Lavender,test?"預覽 · 放棄副本發起人":"放棄副本發起人");
            ImGui.TextColored(Pink,test?"Example Player @ Hades":active!);
        }
        ImGui.End();
    }
}
