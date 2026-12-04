using System;
using System.Collections.Generic;
using System.Linq;
using Bd2.Server.Common.DB;
using Bd2.Server.Common.Proto.Design.common;
using Bd2.Server.Common.Proto.Net;
using Bd2.Server.DAO.Game;

namespace Bd2.Server.Common.Managers;

public class CharManager
{
	private static List<CharTable> _charTables;

	private static List<CharLevelTable> _charLevelTables;

	private static Dictionary<int, CharGrowthTable> _charGrowthTables;

	private static Dictionary<int, int> _expMaterialValues;

	static CharManager()
	{
		try
		{
			_charTables = DesignDbHelper.LoadFromCommon("CharTable", CharTable.Parser);
			_charLevelTables = DesignDbHelper.LoadFromCommon("CharLevelTable", CharLevelTable.Parser);
			_charGrowthTables = DesignDbHelper.LoadFromCommon("CharGrowthTable", CharGrowthTable.Parser)
				.ToDictionary((CharGrowthTable x) => x.Id, (CharGrowthTable x) => x);
			_expMaterialValues = DesignDbHelper.LoadFromCommon("ResourceTable", ResourceTable.Parser)
				.Where((ResourceTable x) => x.Type == 1 && x.MagicValue > 0)
				.ToDictionary((ResourceTable x) => x.Id, (ResourceTable x) => x.MagicValue);
		}
		catch (Exception value)
		{
			Console.WriteLine(value);
			throw;
		}
	}

	public static CharTable GetCharData(int id)
	{
		return _charTables.FirstOrDefault((CharTable x) => x.Id == id);
	}

	public static CharGrowthTable GetCharGrowthData(int id)
	{
		return _charGrowthTables.TryGetValue(id, out CharGrowthTable value) ? value : null;
	}

	public static int GetExpMaterialValue(int itemId)
	{
		if (_expMaterialValues.TryGetValue(itemId, out int value))
		{
			return value;
		}
		return itemId switch
		{
			7 => 200,
			8 => 700,
			9 => 2000,
			_ => 0,
		};
	}

	public static IReadOnlyList<CharTable> GetAll() => _charTables;

	public static string GetDisplayName(CharTable table, string language = "zh-CN")
	{
		return NameTextManager.GetText(table.CharNameTextId, language);
	}

	public static CharTable GetBaseCharData(int id)
	{
		return _charTables.FirstOrDefault((CharTable x) => x.UniqueCharId == id && x.Growthgrade == 1);
	}

	private static int ApplyLevelExpInTier(CharInfoDao cha, int groupId, int maxLevel, int addedExp)
	{
		Dictionary<int, CharLevelTable> rows = _charLevelTables
			.Where((CharLevelTable x) => x.GroupId == groupId)
			.ToDictionary((CharLevelTable x) => x.Id, (CharLevelTable x) => x);
		int level = Math.Max(1, cha.Level);
		int expPool = Math.Max(0, cha.Exp) + Math.Max(0, addedExp);
		double hpGain = 0.0;
		while (level < maxLevel && rows.TryGetValue(level, out CharLevelTable row) && row.LevelupExp > 0)
		{
			if (expPool < row.LevelupExp)
			{
				break;
			}
			expPool -= row.LevelupExp;
			hpGain += row.Health;
			level++;
		}
		cha.Hp += (int)Math.Round(hpGain * 8.0);
		cha.Level = level;
		if (level >= maxLevel)
		{
			cha.Exp = 0;
			return expPool;
		}
		cha.Exp = expPool;
		return 0;
	}

	private static bool TryConsumeClassupItems(Dictionary<(int Type, int Id), int> budget, CharGrowthTable growth)
	{
		int count = Math.Min(growth.ClassupItemType.Count, Math.Min(growth.ClassupItemId.Count, growth.ClassupItemCount.Count));
		if (count <= 0)
		{
			return false;
		}
		for (int i = 0; i < count; i++)
		{
			int req = growth.ClassupItemCount[i];
			if (req <= 0)
			{
				continue;
			}
			var key = (growth.ClassupItemType[i], growth.ClassupItemId[i]);
			if (!budget.TryGetValue(key, out int have) || have < req)
			{
				return false;
			}
		}
		for (int i = 0; i < count; i++)
		{
			int req = growth.ClassupItemCount[i];
			if (req > 0)
			{
				var key = (growth.ClassupItemType[i], growth.ClassupItemId[i]);
				budget[key] -= req;
			}
		}
		return true;
	}

	public static CharInfoDao CharLevelUp(CharInfoDao cha, int groupId, int exp)
	{
		int maxLevel = _charLevelTables.Where((CharLevelTable x) => x.GroupId == groupId).Select((CharLevelTable x) => x.Id).DefaultIfEmpty(100).Max();
		ApplyLevelExpInTier(cha, groupId, maxLevel, exp);
		return cha;
	}

	public static CharInfoDao CharGrowth(CharInfoDao cha, IList<ItemDBInfo> items)
	{
		int expPool = 0;
		var materialBudget = new Dictionary<(int Type, int Id), int>();
		if (items != null)
		{
			foreach (ItemDBInfo item in items)
			{
				if (item.Count <= 0)
				{
					continue;
				}
				int expVal = (item.Type == 8 || item.Type == 0) ? GetExpMaterialValue(item.Id) : 0;
				if (expVal > 0)
				{
					expPool += expVal * item.Count;
				}
				else
				{
					var key = (item.Type, item.Type == 4 ? 0 : item.Id);
					materialBudget[key] = materialBudget.GetValueOrDefault(key) + item.Count;
				}
			}
		}
		for (int step = 0; step < 10; step++)
		{
			CharTable curChar = GetCharData(cha.Id);
			if (curChar == null)
			{
				break;
			}
			CharGrowthTable growth = GetCharGrowthData(curChar.CharGrowthId);
			int lvGroupId = growth?.CharLevelGroupId ?? curChar.CharGrowthId;
			int maxLevel = growth?.MaxLevel > 0 ? growth.MaxLevel : 100;
			expPool = ApplyLevelExpInTier(cha, lvGroupId, maxLevel, expPool);
			if (cha.Level >= maxLevel && curChar.NextCharId > 0 && growth != null && TryConsumeClassupItems(materialBudget, growth))
			{
				cha.Id = curChar.NextCharId;
				continue;
			}
			break;
		}
		return cha;
	}
}
