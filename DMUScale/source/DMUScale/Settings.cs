using System;
using Dalamud.Configuration;

namespace DMUScale;

[Serializable]
public sealed class Settings : IPluginConfiguration
{
	public bool Enabled = true;

	public bool Boss = true;

	public bool Clone = true;

	public bool Pair = true;

	public bool Holes = true;

	public bool Timed = true;

	public bool Ring = true;

	public bool Red = true;

	public bool ClearEffects;

	public float HoleFillTransparency = 68.62745f;

	public float HoleEdgeTransparency;

	public int Mask = 8127;

	public bool Practice = true;

	public bool XmlSizes = true;

	public int Percent = 100;

	public int BossPercent = 150;

	public int ClonePercent = 150;

	public int ChaosPercent = 125;

	public int ExdeathPercent = 125;

	public int Version { get; set; } = 1;
}
