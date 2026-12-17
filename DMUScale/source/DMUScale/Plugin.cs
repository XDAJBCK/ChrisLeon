using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.Command;
using Dalamud.Hooking;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.FFXIV.Common.Math;

namespace DMUScale;

public sealed class Plugin : IDalamudPlugin, IDisposable
{
	private readonly record struct Key(ulong ObjectId, uint BaseId, nint Address, nint Draw);

	private readonly record struct Change(FFXIVClientStructs.FFXIV.Common.Math.Vector3 Original, FFXIVClientStructs.FFXIV.Common.Math.Vector3 Applied);

	private readonly record struct Entry(uint Id, nint Address, uint Base, int Group, double Due);

	private readonly IDalamudPluginInterface pi;

	private readonly IClientState client;

	private readonly IObjectTable objects;

	private readonly ICommandManager commands;

	private readonly IFramework framework;

	private readonly Settings cfg;

	private bool show;

	private bool loaded;

	private uint clockAction;

	private ulong clockActor;

	private int matched;

	private int simulated;

	private double nextCheck;

	private double started = double.NegativeInfinity;

	private const string Cmd = "/dmuscale";

	private readonly Dictionary<Key, Change> changed = new Dictionary<Key, Change>();

	private readonly HashSet<Key> seen = new HashSet<Key>();

	private readonly List<Key> expired = new List<Key>();

	private readonly IGameGui gui;

	private Hook<ActionEffectHandler.Delegates.Receive>? hook;

	private readonly ConcurrentQueue<Entry> incoming = new ConcurrentQueue<Entry>();

	private readonly List<Entry> pending = new List<Entry>();

	private readonly List<System.Numerics.Vector3> holes = new List<System.Numerics.Vector3>();

	private uint lastZone;

	private volatile int modes;

	private int redraws;

	private int practiceRedraws;

	private static double Now => (double)Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

	public unsafe Plugin(IDalamudPluginInterface pi, IClientState client, IObjectTable objects, ICommandManager commands, IFramework framework, IGameGui gui, IGameInteropProvider interop, IPluginLog log)
	{
		this.pi = pi;
		this.client = client;
		this.objects = objects;
		this.commands = commands;
		this.framework = framework;
		cfg = (pi.GetPluginConfig() as Settings) ?? new Settings();
		this.gui = gui;
		try
		{
			hook = interop.HookFromAddress<ActionEffectHandler.Delegates.Receive>(ActionEffectHandler.Addresses.Receive.Value, Receive);
			hook.Enable();
		}
		catch (Exception exception)
		{
			hook?.Dispose();
			hook = null;
			log.Error(exception, "DMU Scale effect listener unavailable");
		}
		commands.AddHandler("/dmuscale", new CommandInfo(Handle)
		{
			HelpMessage = "絕妖星縮放設定  /dmuscale on | off | test"
		});
		pi.UiBuilder.Draw += Draw;
		pi.UiBuilder.OpenConfigUi += Open;
		framework.Update += Update;
	}

	private void Open()
	{
		show = true;
	}

	private void Handle(string cmd, string args)
	{
		switch (args.Trim().ToLowerInvariant())
		{
		case "test":
			show = true;
			return;
		case "off":
			cfg.Enabled = false;
			break;
		case "on":
			cfg.Enabled = true;
			break;
		default:
			show = !show;
			return;
		}
		pi.SavePluginConfig(cfg);
	}

	private void Draw()
	{
		DrawHoles();
		if (!show)
		{
			return;
		}
		ImGui.SetNextWindowSize(new System.Numerics.Vector2(540f, 650f), ImGuiCond.FirstUseEver);
		bool flag = ImGui.Begin("DMU Scale | 絕妖星亂舞", ref show);
		try
		{
			if (flag)
			{
				ImU8String text = new ImU8String(33, 1);
				text.AppendLiteral("DMU Scale 1.7.0 · ChrisLeon · 地圖 ");
				text.AppendFormatted(client.TerritoryType);
				ImGui.Text(text);
				ImU8String text2 = new ImU8String(19, 3);
				text2.AppendLiteral("偵測到 ");
				text2.AppendFormatted(matched);
				text2.AppendLiteral(" · 已調整 ");
				text2.AppendFormatted(changed.Count);
				text2.AppendLiteral(" · 練習模型 ");
				text2.AppendFormatted(simulated);
				ImGui.Text(text2);
				ImGui.Text((!loaded) ? "AnoMech 未載入" : ((!cfg.Practice) ? "AnoMech 支援已關閉" : ((simulated > 0) ? "AnoMech · 絕妖星練習中" : "AnoMech · 等待絕妖星模型")));
				bool flag2 = ImGui.Checkbox("啟用 DMU Scale", ref cfg.Enabled);
				flag2 |= ImGui.Checkbox("支援 AnoMech 練習（縮放、黑洞圈、清除特效）", ref cfg.Practice);
				ImGui.Separator();
				ImGui.Text("P2 · 100% = ACT 原值");
				flag2 |= ImGui.Checkbox("本體", ref cfg.Boss);
				ImGui.SameLine();
				ImGui.BeginDisabled(!cfg.Boss);
				flag2 |= ImGui.SliderInt("本體 (%)", ref cfg.BossPercent, 25, 250);
				ImGui.EndDisabled();
				flag2 |= ImGui.Checkbox("分身", ref cfg.Clone);
				ImGui.SameLine();
				ImGui.BeginDisabled(!cfg.Clone);
				flag2 |= ImGui.SliderInt("分身 (%)", ref cfg.ClonePercent, 25, 250);
				ImGui.EndDisabled();
				cfg.BossPercent = Math.Clamp(cfg.BossPercent, 25, 250);
				cfg.ClonePercent = Math.Clamp(cfg.ClonePercent, 25, 250);
				if (ImGui.Button("P2 放大預設 150%"))
				{
					cfg.BossPercent = (cfg.ClonePercent = 150);
					flag2 = true;
				}
				ImGui.SameLine();
				if (ImGui.Button("P2 ACT 原值 100%"))
				{
					cfg.BossPercent = (cfg.ClonePercent = 100);
					flag2 = true;
				}
				ImGui.Separator();
				flag2 |= ImGui.Checkbox("P3 雙王縮放 · DMU / AnoMech", ref cfg.Pair);
				ImGui.BeginDisabled(!cfg.Pair);
				ImGui.Text("雙王獨立調整 · 100% = ACT 原值");
				flag2 |= ImGui.SliderInt("Chaos (%)", ref cfg.ChaosPercent, 25, 250);
				flag2 |= ImGui.SliderInt("Exdeath (%)", ref cfg.ExdeathPercent, 25, 250);
				cfg.ChaosPercent = Math.Clamp(cfg.ChaosPercent, 25, 250);
				cfg.ExdeathPercent = Math.Clamp(cfg.ExdeathPercent, 25, 250);
				if (ImGui.Button("雙王放大預設 125%"))
				{
					cfg.ChaosPercent = (cfg.ExdeathPercent = 125);
					flag2 = true;
				}
				ImGui.SameLine();
				if (ImGui.Button("雙王 ACT 原值 100%"))
				{
					cfg.ChaosPercent = (cfg.ExdeathPercent = 100);
					flag2 = true;
				}
				ImGui.EndDisabled();
				ImGui.Separator();
				double num = Now - started;
				if (num >= 0.0 && num < 10.0)
				{
					ImU8String text3 = new ImU8String(16, 3);
					text3.AppendLiteral("本色出演的我 · ");
					text3.AppendFormatted(clockAction, "X");
					text3.AppendLiteral(" · ");
					text3.AppendFormatted(num, "F1");
					text3.AppendLiteral("s · ");
					text3.AppendFormatted((num < 3.7) ? "等待" : Rules.Timeline(num).ToString("F2"));
					ImGui.Text(text3);
				}
				else
				{
					ImGui.Text("本色出演的我 · 等待讀條");
				}
				ImGui.Separator();
				flag2 |= ImGui.Checkbox("P3 場內黑洞 · 0.3", ref cfg.Holes);
				flag2 |= ImGui.Checkbox("本色出演的我 · 20 → 4 → 20", ref cfg.Timed);
				flag2 |= ImGui.Checkbox("黑洞使用 ACT 原值", ref cfg.XmlSizes);
				ImGui.BeginDisabled(cfg.XmlSizes);
				ImGui.Text("自訂黑洞比例 (%)");
				flag2 |= ImGui.SliderInt("##ratio", ref cfg.Percent, 25, 100);
				ImGui.EndDisabled();
				flag2 |= EffectOptions();
				if (ImGui.Button("縮放套用 ACT 預設"))
				{
					cfg.Boss = (cfg.Clone = (cfg.Pair = (cfg.Holes = (cfg.Timed = true))));
					cfg.XmlSizes = (cfg.Enabled = (cfg.Practice = true));
					cfg.Percent = (cfg.BossPercent = (cfg.ClonePercent = (cfg.ChaosPercent = (cfg.ExdeathPercent = 100))));
					flag2 = true;
				}
				ImGui.SameLine();
				if (ImGui.Button("停用並還原"))
				{
					cfg.Enabled = false;
					flag2 = true;
				}
				if (flag2)
				{
					pi.SavePluginConfig(cfg);
				}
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
			loaded = pi.InstalledPlugins.Any((IExposedPlugin x) => x.IsLoaded && string.Equals(x.InternalName, "AnoMech", StringComparison.OrdinalIgnoreCase));
			nextCheck = Now + 1.0;
		}
		Tick(cfg.Enabled && client.IsLoggedIn && (client.TerritoryType == 1363 || loaded));
	}

	private unsafe void Tick(bool active)
	{
		matched = (simulated = 0);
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
			ulong num = 0uL;
			uint num2 = 0u;
			double num3 = 0.0;
			foreach (IGameObject @object in objects)
			{
				if (!(@object is IBattleNpc battleNpc) || !Rules.Accept(Rules.Modes(territoryType, loaded, cfg.Practice), battleNpc.EntityId))
				{
					continue;
				}
				if (battleNpc.BaseId == 19504)
				{
					num = battleNpc.GameObjectId;
				}
				if (battleNpc.IsCasting && num2 != 47854)
				{
					uint castActionId = battleNpc.CastActionId;
					double num4 = Rules.CastOffset(castActionId, battleNpc.BaseId);
					if (double.IsFinite(num4) && float.IsFinite(battleNpc.CurrentCastTime))
					{
						num2 = castActionId;
						num3 = now - (double)Math.Clamp(battleNpc.CurrentCastTime, 0f, 10f) + num4;
					}
				}
			}
			if (num == 0L || clockActor != num)
			{
				ClearClock();
			}
			if (num != 0L && num2 != 0 && (now - started >= 10.0 || (num2 == 47854 && clockAction != 47854)))
			{
				clockActor = num;
				clockAction = num2;
				started = num3;
			}
		}
		else
		{
			ClearClock();
		}
		seen.Clear();
		foreach (IGameObject object2 in objects)
		{
			if (!(object2 is IBattleNpc) || !Rules.Supported(object2.BaseId))
			{
				continue;
			}
			bool flag = loaded && Rules.SimId(object2.EntityId);
			bool flag2 = active && Rules.Eligible(territoryType, object2.BaseId, object2.EntityId, loaded, cfg.Practice);
			if (!flag2 && changed.Count == 0 && !flag)
			{
				continue;
			}
			if (flag2 && cfg.Ring && object2.BaseId == 19512)
			{
				holes.Add(object2.Position);
			}
			GameObject* address = (GameObject*)object2.Address;
			if (address == null || address->BaseId != object2.BaseId || address->DrawObject == null)
			{
				continue;
			}
			FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object* drawObject = (FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object*)address->DrawObject;
			if (flag2 && flag)
			{
				simulated++;
			}
			if (flag2)
			{
				matched++;
			}
			Key key = new Key(object2.GameObjectId, object2.BaseId, object2.Address, (nint)drawObject);
			FFXIVClientStructs.FFXIV.Common.Math.Vector3 scale = drawObject->Scale;
			Change value;
			bool flag3 = changed.TryGetValue(key, out value) && Same(scale, value.Applied);
			FFXIVClientStructs.FFXIV.Common.Math.Vector3 vector = (flag3 ? value.Original : scale);
			System.Numerics.Vector3 position = object2.Position;
			float target = ((flag2 && (object2.BaseId != 19504 || object2.GameObjectId == clockActor)) ? Rules.Limit(object2.BaseId, cfg.Boss, cfg.Clone, cfg.Pair, Effects.ScaleHoles(cfg.Holes, cfg.Ring), cfg.Timed, position.X, position.Z, now - started) : 0f);
			float num5 = Rules.Target(object2.BaseId, target, cfg.XmlSizes, cfg.Percent, cfg.ChaosPercent, cfg.ExdeathPercent, cfg.BossPercent, cfg.ClonePercent);
			if (!(num5 > 0f) || !(vector.X > 0f) || !(vector.Y > 0f) || !(vector.Z > 0f) || !float.IsFinite(vector.X + vector.Y + vector.Z))
			{
				if (flag3)
				{
					Apply(drawObject, vector);
				}
				continue;
			}
			FFXIVClientStructs.FFXIV.Common.Math.Vector3 vector2 = vector;
			float num6 = num5 / vector.X;
			vector2.X = num5;
			vector2.Y *= num6;
			vector2.Z *= num6;
			if (Same(vector, vector2))
			{
				if (flag3)
				{
					Apply(drawObject, vector);
				}
				continue;
			}
			if (!Same(scale, vector2))
			{
				Apply(drawObject, vector2);
			}
			changed[key] = new Change(vector, vector2);
			seen.Add(key);
		}
		expired.Clear();
		foreach (Key key2 in changed.Keys)
		{
			if (!seen.Contains(key2))
			{
				expired.Add(key2);
			}
		}
		foreach (Key item in expired)
		{
			changed.Remove(item);
		}
	}

	private void ClearClock()
	{
		clockActor = 0uL;
		clockAction = 0u;
		started = double.NegativeInfinity;
	}

	private static bool Same(FFXIVClientStructs.FFXIV.Common.Math.Vector3 a, FFXIVClientStructs.FFXIV.Common.Math.Vector3 b)
	{
		if (a.X == b.X && a.Y == b.Y)
		{
			return a.Z == b.Z;
		}
		return false;
	}

	private unsafe static void Apply(FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object* draw, FFXIVClientStructs.FFXIV.Common.Math.Vector3 value)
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
		commands.RemoveHandler("/dmuscale");
		if (framework.IsInFrameworkUpdateThread)
		{
			Tick(active: false);
		}
		else if (changed.Count != 0)
		{
			framework.RunOnFrameworkThread(delegate
			{
				Tick(active: false);
			});
		}
	}

	private unsafe void Receive(uint id, Character* source, System.Numerics.Vector3* pos, ActionEffectHandler.Header* header, ActionEffectHandler.TargetEffects* targets, GameObjectId* ids)
	{
		if (source != null && header != null && Rules.Accept(modes, id))
		{
			int num = Effects.Lookup(header->ActionId);
			if (num >= 0 && incoming.Count < 256)
			{
				incoming.Enqueue(new Entry(id, (nint)source, ((GameObject*)source)->BaseId, num, Now + (double)Effects.Groups[num].Delay * 0.001));
			}
		}
		hook.Original(id, source, pos, header, targets, ids);
	}

	private unsafe void ProcessEffects(bool active)
	{
		uint territoryType = client.TerritoryType;
		int num = ((active && cfg.ClearEffects && hook != null) ? Rules.Modes(territoryType, loaded, cfg.Practice) : 0);
		if (num != modes || lastZone != territoryType)
		{
			modes = 0;
			incoming.Clear();
			pending.Clear();
			modes = num;
		}
		lastZone = territoryType;
		if (num == 0)
		{
			return;
		}
		while (true)
		{
			if (!incoming.TryDequeue(out var item))
			{
				break;
			}
			if (Rules.Accept(num, item.Id) && Effects.Allow(cfg.Mask, item.Group, cfg.Ring) && pending.Count < 512 && !pending.Exists((Entry entry) => entry.Id == item.Id && entry.Group == item.Group && Math.Abs(entry.Due - item.Due) < 0.08))
			{
				pending.Add(item);
			}
		}
		double now = Now;
		for (int num2 = pending.Count - 1; num2 >= 0; num2--)
		{
			Entry p = pending[num2];
			if (!Rules.Accept(num, p.Id) || !Effects.Allow(cfg.Mask, p.Group, cfg.Ring))
			{
				pending.RemoveAt(num2);
			}
			else if (now < p.Due)
			{
				if (Rules.SimId(p.Id) && FindActor(p) == null)
				{
					pending.RemoveAt(num2);
				}
			}
			else
			{
				pending.RemoveAt(num2);
				if (!(now - p.Due > 0.5))
				{
					IBattleNpc battleNpc = FindActor(p);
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
		IBattleNpc battleNpc = objects.SearchByEntityId(p.Id) as IBattleNpc;
		if (battleNpc == null && Rules.SimId(p.Id))
		{
			foreach (IGameObject @object in objects)
			{
				if (@object is IBattleNpc battleNpc2 && battleNpc2.EntityId == p.Id)
				{
					battleNpc = battleNpc2;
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

	private void DrawHoles()
	{
		if (!cfg.Enabled || !cfg.Ring || holes.Count == 0 || !client.IsLoggedIn || lastZone != client.TerritoryType)
		{
			return;
		}
		ImDrawListPtr backgroundDrawList = ImGui.GetBackgroundDrawList();
		Span<System.Numerics.Vector2> span = stackalloc System.Numerics.Vector2[64];
		int rgb = (cfg.Red ? 4210943 : 16756800);
		uint num = Effects.RingColor((uint)rgb, cfg.HoleFillTransparency);
		uint num2 = Effects.RingColor((uint)rgb, cfg.HoleEdgeTransparency);
		if (num >> 24 == 0 && num2 >> 24 == 0)
		{
			return;
		}
		foreach (System.Numerics.Vector3 hole in holes)
		{
			bool flag = true;
			bool inView;
			for (int i = 0; i < 64; i++)
			{
				float x = (float)Math.PI * 2f * (float)i / 64f;
				if (!gui.WorldToScreen(hole + new System.Numerics.Vector3(2f * MathF.Cos(x), 0.03f, 2f * MathF.Sin(x)), out var screenPos, out inView))
				{
					flag = false;
					break;
				}
				span[i] = screenPos;
			}
			if (!flag)
			{
				continue;
			}
			if (num >> 24 != 0 && gui.WorldToScreen(hole + new System.Numerics.Vector3(0f, 0.03f, 0f), out var screenPos2, out inView))
			{
				for (int j = 0; j < 64; j++)
				{
					backgroundDrawList.AddTriangleFilled(screenPos2, span[j], span[(j + 1) % 64], num);
				}
			}
			if (num2 >> 24 != 0)
			{
				for (int k = 0; k < 64; k++)
				{
					backgroundDrawList.AddLine(span[k], span[(k + 1) % 64], num2, 3f);
				}
			}
		}
	}

	private bool EffectOptions()
	{
		bool flag = ImGui.Checkbox("P3 黑洞危險圈 · 半徑 2m", ref cfg.Ring);
		ImGui.SameLine();
		flag |= ImGui.Checkbox("紅色（取消為藍色）", ref cfg.Red);
		ImGui.BeginDisabled(!cfg.Ring);
		flag |= ImGui.SliderFloat("黑洞填色透明度", ref cfg.HoleFillTransparency, 0f, 100f, "%.0f%%", ImGuiSliderFlags.AlwaysClamp);
		flag |= ImGui.SliderFloat("黑洞外框透明度", ref cfg.HoleEdgeTransparency, 0f, 100f, "%.0f%%", ImGuiSliderFlags.AlwaysClamp);
		ImGui.EndDisabled();
		if (!cfg.Ring)
		{
			ImGui.Text("關圈時暫停黑洞縮放及黑洞特效清除");
		}
		ImGui.Separator();
		ImGui.Text("清除特效 · DMU / AnoMech · 請勿與 ACT 重複開啟");
		if (hook == null)
		{
			ImGui.Text("無法載入清除功能，請查看日誌");
			return flag;
		}
		flag |= ImGui.Checkbox("啟用清除特效", ref cfg.ClearEffects);
		ImGui.SameLine();
		ImU8String text = new ImU8String(22, 2);
		text.AppendLiteral("重繪次數 · DMU ");
		text.AppendFormatted(redraws);
		text.AppendLiteral(" / AnoMech ");
		text.AppendFormatted(practiceRedraws);
		ImGui.Text(text);
		if (ImGui.Button("選取全部 13 組"))
		{
			cfg.Mask = 8191;
			flag = true;
		}
		ImGui.SameLine();
		if (ImGui.Button("排除黑洞（12 組）"))
		{
			cfg.Mask = 8127;
			flag = true;
		}
		ImGui.SameLine();
		if (ImGui.Button("全不選"))
		{
			cfg.Mask = 0;
			flag = true;
		}
		for (int i = 0; i < Effects.Groups.Length; i++)
		{
			(string, int, uint[]) tuple = Effects.Groups[i];
			bool v = (cfg.Mask & (1 << i)) != 0;
			ImGui.BeginDisabled(i == 6 && !cfg.Ring);
			ImU8String label = new ImU8String(6, 2);
			label.AppendFormatted(tuple.Item1);
			label.AppendLiteral(" · ");
			label.AppendFormatted(tuple.Item2);
			label.AppendLiteral(" ms");
			if (ImGui.Checkbox(label, ref v))
			{
				cfg.Mask ^= 1 << i;
				flag = true;
			}
			ImGui.EndDisabled();
		}
		return flag;
	}
}
