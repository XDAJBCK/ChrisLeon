using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
namespace PortraitStudio;

internal sealed class Glass : IDisposable
{
    private int colors,vars;
    internal static readonly Vector4 Accent = new(.65f,.2f,.43f,1);
    internal static readonly Vector4 Light = new(1,.66f,.84f,1);
    internal static float U => ImGui.GetFontSize();
    internal Glass()
    {
        void C(ImGuiCol id,Vector4 col){ ImGui.PushStyleColor(id,col);colors++; }
        void V(ImGuiStyleVar id,float value){ImGui.PushStyleVar(id,value);vars++;}
        C(ImGuiCol.WindowBg,new(.081f,.062f,.137f,.975f));
        C(ImGuiCol.ChildBg,new(.125f,.095f,.18f,.82f));
        C(ImGuiCol.Text,new(.976f,.952f,1,1));
        C(ImGuiCol.TextDisabled,new(.72f,.68f,.8f,1));
        C(ImGuiCol.Border,new(.66f,.55f,.83f,.62f));
        C(ImGuiCol.Separator,new(.53f,.44f,.68f,.42f));
        C(ImGuiCol.FrameBg,new(.19f,.15f,.26f,1));
        C(ImGuiCol.FrameBgHovered,new(.30f,.23f,.39f,1));
        C(ImGuiCol.FrameBgActive,Accent);
        C(ImGuiCol.Button,new(.205f,.16f,.298f,1));
        C(ImGuiCol.ButtonHovered,Vector4.Lerp(Accent,Light,.2f));
        C(ImGuiCol.ButtonActive,Accent);
        C(ImGuiCol.CheckMark,Light);
        C(ImGuiCol.SliderGrab,Light);
        C(ImGuiCol.Header,new(.27f,.20f,.36f,1));
        C(ImGuiCol.HeaderHovered,Accent);
        C(ImGuiCol.HeaderActive,Accent);
        C(ImGuiCol.Tab,new(.18f,.14f,.24f,1));
        C(ImGuiCol.TabHovered,Vector4.Lerp(Accent,Light,.15f));
        C(ImGuiCol.TabActive,Accent);
        V(ImGuiStyleVar.WindowRounding,12);
        V(ImGuiStyleVar.WindowBorderSize,1);
        V(ImGuiStyleVar.ChildRounding,9);
        V(ImGuiStyleVar.FrameRounding,7);
        V(ImGuiStyleVar.TabRounding,6);
        V(ImGuiStyleVar.GrabRounding,6);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding,new Vector2(14,12));vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding,new Vector2(8,5));vars++;
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing,new Vector2(6,7));vars++;
    }
    public void Dispose(){ImGui.PopStyleVar(vars);ImGui.PopStyleColor(colors);}
    internal static void Header(ITextureProvider provider,string title,float width,ref bool open,ref bool minimized)
    {
        var tex=provider.GetFromManifestResource(typeof(Glass).Assembly,"Studio.png").GetWrapOrDefault();
        float x=ImGui.GetCursorPosX();
        var pos=ImGui.GetCursorScreenPos();
        ImGui.InvisibleButton("##drag",new Vector2(Math.Max(U,width-4*U-2*ImGui.GetStyle().ItemSpacing.X),2*U));
        if(ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
            ImGui.SetWindowPos(ImGui.GetWindowPos()+ImGui.GetIO().MouseDelta);
        var draw=ImGui.GetWindowDrawList();
        if(tex!=null) draw.AddImageRounded(tex.Handle,pos,pos+new Vector2(U*2),Vector2.Zero,Vector2.One,0xffffffff,U*.4f);
        draw.AddText(pos+new Vector2(2.55f*U,.48f*U),0xfffcf5ff,title);
        ImGui.SameLine(x+width-4*U-ImGui.GetStyle().ItemSpacing.X);
        if(ImGui.Button(minimized ? "+##toggleSize" : "−##toggleSize",new Vector2(2*U,1.8f*U)))
            minimized=!minimized;
        ImGui.SameLine(x+width-2*U);
        if(ImGui.Button("×##close",new Vector2(2*U,1.8f*U)))open=false;
        if(!minimized)ImGui.Separator();
    }
    internal static bool Button(string label,float width,bool active,float height=1.95f)
    {
        ImGui.PushStyleColor(ImGuiCol.Button,active?Accent:new Vector4(.18f,.14f,.25f,1));
        ImGui.PushStyleColor(ImGuiCol.Border,active?Light:new Vector4(.63f,.53f,.76f,.65f));
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize,active?1.6f:1f);
        try{return ImGui.Button(label,new Vector2(width,U*height));}
        finally{ImGui.PopStyleVar();ImGui.PopStyleColor(2);}
    }
}
