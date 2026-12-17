using System;

namespace DMUScale;

public static class Rules
{
	public const int Live = 1;

	public const int Practice = 2;

	public const int DefaultP2Percent = 150;

	public const int DefaultBossPercent = 125;

	public static bool SimId(uint entityId)
	{
		if (entityId >= 1073806848)
		{
			return entityId < 1073807104;
		}
		return false;
	}

	public static int Modes(uint zone, bool loaded, bool practice)
	{
		return ((zone == 1363) ? 1 : 0) | ((loaded && practice) ? 2 : 0);
	}

	public static bool Accept(int modes, uint id)
	{
		if (id >> 28 == 4)
		{
			return (modes & ((!SimId(id)) ? 1 : 2)) != 0;
		}
		return false;
	}

	public static bool Supported(uint id)
	{
		switch (id)
		{
		case 19504u:
		case 19506u:
		case 19508u:
		case 19509u:
		case 19512u:
		case 19513u:
			return true;
		default:
			return false;
		}
	}

	public static bool Eligible(uint territory, uint id, uint entity, bool loaded, bool enabled)
	{
		if (Supported(id))
		{
			return Accept(Modes(territory, loaded, enabled), entity);
		}
		return false;
	}

	public static double CastOffset(uint action, uint id)
	{
		switch (action)
		{
		case 47854u:
			return 0.0;
		case 47852u:
			if (id == 19504)
			{
				return 0.04;
			}
			break;
		case 47853u:
			if (id == 19504)
			{
				return 0.09;
			}
			break;
		}
		return double.NaN;
	}

	public static float Target(uint id, float target, bool xml, int percent, int chaos, int exdeath, int boss, int clone)
	{
		return id switch
		{
			19506u => target * (float)Math.Clamp(boss, 25, 250) / 100f, 
			19513u => target * (float)Math.Clamp(clone, 25, 250) / 100f, 
			19508u => target * (float)Math.Clamp(chaos, 25, 250) / 100f, 
			19509u => target * (float)Math.Clamp(exdeath, 25, 250) / 100f, 
			_ => FixedOrTimed(id, target, xml, percent), 
		};
	}

	public static float FixedOrTimed(uint id, float target, bool xml, int percent)
	{
		if (!xml && id != 19504)
		{
			return target * ((float)Math.Clamp(percent, 25, 100) * 0.01f);
		}
		return target;
	}

	public static float Limit(uint id, bool p2, bool clone, bool p3, bool holes, bool timed, float x, float z, double t)
	{
		switch (id)
		{
		case 19506u:
			if (p2)
			{
				return 2f;
			}
			break;
		case 19513u:
			if (clone)
			{
				return 1f;
			}
			break;
		case 19508u:
			if (p3)
			{
				return 0.4f;
			}
			break;
		case 19509u:
			if (p3)
			{
				return 1.8f;
			}
			break;
		case 19512u:
			if (holes && (x - 100f) * (x - 100f) + (z - 100f) * (z - 100f) < 256f)
			{
				return 0.3f;
			}
			break;
		case 19504u:
			if (timed)
			{
				return Timeline(t);
			}
			break;
		}
		return 0f;
	}

	public static float Timeline(double t)
	{
		if (!(t < 3.7) && !(t >= 10.0))
		{
			if (!(t < 4.2))
			{
				if (!(t < 5.2))
				{
					if (!(t < 8.5))
					{
						if (t < 9.5)
						{
							return (float)(4.0 + 16.0 * (t - 8.5));
						}
						return 20f;
					}
					return 4f;
				}
				return (float)(20.0 - 16.0 * (t - 4.2));
			}
			return 20f;
		}
		return 0f;
	}
}
