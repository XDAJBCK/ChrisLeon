using System;

namespace DMUScale;

public static class Effects
{
	public const int Hole = 6;

	public static readonly (string Name, int Delay, uint[] Actions)[] Groups = new(string, int, uint[])[13]
	{
		("P1 波動炮", 600, new uint[1] { 47784u }),
		("P1 冰／雷", 800, new uint[4] { 47768u, 47774u, 47775u, 47777u }),
		("P2 光之波動（塔）", 0, new uint[1] { 47806u }),
		("P2 遺棄末世", 2500, new uint[1] { 47804u }),
		("P2 XX終結（超級跳）", 0, new uint[4] { 47830u, 47831u, 47832u, 47833u }),
		("P3 深層痛楚", 1000, new uint[1] { 47858u }),
		("P3 黑洞", 1000, new uint[1] { 47867u }),
		("P3 地震", 2500, new uint[1] { 50546u }),
		("P4 火月環", 1000, new uint[1] { 47907u }),
		("P4 海嘯／烈焰", 1500, new uint[2] { 47904u, 47905u }),
		("P5 洪水（直條）", 800, new uint[1] { 49769u }),
		("P5 混沌洪水（分攤）", 0, new uint[1] { 47951u }),
		("P5 軟狂暴", 1000, new uint[2] { 47925u, 47926u })
	};

	public const int All = 8191;

	public const int Recommended = 8127;

	internal static uint RingColor(uint rgb, float transparency)
	{
		float num = (float.IsFinite(transparency) ? Math.Clamp(transparency, 0f, 100f) : 0f);
		uint num2 = (uint)MathF.Round(255f * (1f - num / 100f));
		return (rgb & 0xFFFFFF) | (num2 << 24);
	}

	public static bool ScaleHoles(bool enabled, bool ring)
	{
		return enabled && ring;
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

	public static bool Allow(int mask, int i, bool ring)
	{
		if (i >= 0 && i < Groups.Length && (mask & (1 << i)) != 0)
		{
			return i != 6 || ring;
		}
		return false;
	}
}
