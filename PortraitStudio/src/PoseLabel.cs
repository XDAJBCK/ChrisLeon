namespace PortraitStudio;
internal static class PoseLabel
{
    internal static string Format(string title,string source,ushort id)
    {
        var label=title.Length==0 ? source : source.Length==0 || title==source ? title : $"{title} ({source})";
        return label.Length==0 ? $"#{id}" : $"{label}  #{id}";
    }
}
