namespace PortraitStudio;
internal readonly record struct PartyKey(string Name, uint World, int Job, string Id);
internal static class PartyHistory
{
    internal static bool Other(string me, string who) =>
        !string.IsNullOrWhiteSpace(me) && !string.IsNullOrWhiteSpace(who) &&
        !string.Equals(me.Trim(),who.Trim(),StringComparison.OrdinalIgnoreCase);
    internal static void Add<T>(List<T> rows,T item,Func<T,PartyKey> key)
    {
        var id = key(item);
        rows.RemoveAll(x=>key(x)==id);
        rows.Insert(0,item);
        if (rows.Count>100) rows.RemoveRange(100,rows.Count-100);
    }
}
