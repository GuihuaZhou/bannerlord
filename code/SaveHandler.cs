using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ModuleManager;

namespace TaleWorlds.CampaignSystem
{
	// Token: 0x020000AE RID: 174
	public class SaveHandler
	{
		// Token: 0x17000545 RID: 1349
		// (get) Token: 0x060013D4 RID: 5076 RVA: 0x0005D981 File Offset: 0x0005BB81
		// (set) Token: 0x060013D5 RID: 5077 RVA: 0x0005D989 File Offset: 0x0005BB89
		public IMainHeroVisualSupplier MainHeroVisualSupplier { get; set; }

		// Token: 0x17000546 RID: 1350
		// (get) Token: 0x060013D6 RID: 5078 RVA: 0x0005D992 File Offset: 0x0005BB92
		public bool IsSaving
		{
			get
			{
				return !this.SaveArgsQueue.IsEmpty<SaveHandler.SaveArgs>();
			}
		}

		// Token: 0x17000547 RID: 1351
		// (get) Token: 0x060013D7 RID: 5079 RVA: 0x0005D9A2 File Offset: 0x0005BBA2
		public string IronmanModSaveName
		{
			get
			{
				return "Ironman" + Campaign.Current.UniqueGameId;
			}
		}

		// Token: 0x17000548 RID: 1352
		// (get) Token: 0x060013D8 RID: 5080 RVA: 0x0005D9B8 File Offset: 0x0005BBB8
		private bool _isAutoSaveEnabled
		{
			get
			{
				return this.AutoSaveInterval > -1;
			}
		}

		// Token: 0x17000549 RID: 1353
		// (get) Token: 0x060013D9 RID: 5081 RVA: 0x0005D9C3 File Offset: 0x0005BBC3
		private double _autoSavePriorityTimeLimit
		{
			get
			{
				return (double)this.AutoSaveInterval * 0.75;
			}
		}

		// Token: 0x1700054A RID: 1354
		// (get) Token: 0x060013DA RID: 5082 RVA: 0x0005D9D6 File Offset: 0x0005BBD6
		public int AutoSaveInterval
		{
			get
			{
				ISaveManager sandBoxSaveManager = Campaign.Current.SandBoxManager.SandBoxSaveManager;
				if (sandBoxSaveManager == null)
				{
					return 15;
				}
				return sandBoxSaveManager.GetAutoSaveInterval();
			}
		}

		// Token: 0x060013DB RID: 5083 RVA: 0x0005D9F3 File Offset: 0x0005BBF3
		public void QuickSaveCurrentGame()
		{
			this.SetSaveArgs(SaveHandler.SaveArgs.SaveMode.QuickSave, null);
		}

		// Token: 0x060013DC RID: 5084 RVA: 0x0005D9FD File Offset: 0x0005BBFD
		public void SaveAs(string saveName)
		{
			this.SetSaveArgs(SaveHandler.SaveArgs.SaveMode.SaveAs, saveName);
		}

		// Token: 0x060013DD RID: 5085 RVA: 0x0005DA08 File Offset: 0x0005BC08
		private void TryAutoSave(bool isPriority)
		{
			MapState mapState;
			if (this._isAutoSaveEnabled && (mapState = (GameStateManager.Current.ActiveState as MapState)) != null && !mapState.MapConversationActive)
			{
				double totalMinutes = (DateTime.Now - this._lastAutoSaveTime).TotalMinutes;
				double num = isPriority ? this._autoSavePriorityTimeLimit : ((double)this.AutoSaveInterval);
				if (totalMinutes > num)
				{
					this.SetSaveArgs(SaveHandler.SaveArgs.SaveMode.AutoSave, null);
				}
			}
		}

		// Token: 0x060013DE RID: 5086 RVA: 0x0005DA6E File Offset: 0x0005BC6E
		public void CampaignTick()
		{
			if (Campaign.Current.TimeControlMode != CampaignTimeControlMode.Stop)
			{
				this.TryAutoSave(false);
			}
		}

		// Token: 0x060013DF RID: 5087 RVA: 0x0005DA84 File Offset: 0x0005BC84
		internal void SaveTick()
		{
			if (!this.SaveArgsQueue.IsEmpty<SaveHandler.SaveArgs>())
			{
				switch (this._saveStep)
				{
				case SaveHandler.SaveSteps.PreSave:
					this._saveStep++;
					this.OnSaveStarted();
					return;
				case SaveHandler.SaveSteps.Saving:
				{
					this._saveStep++;
					CampaignEventDispatcher.Instance.OnBeforeSave();
					if (CampaignOptions.IsIronmanMode)
					{
						MBSaveLoad.SaveAsCurrentGame(this.GetSaveMetaData(), this.IronmanModSaveName, new Action<ValueTuple<SaveResult, string>>(this.OnSaveCompleted));
						return;
					}
					SaveHandler.SaveArgs saveArgs = this.SaveArgsQueue.Peek();
					switch (saveArgs.Mode)
					{
					case SaveHandler.SaveArgs.SaveMode.SaveAs:
						MBSaveLoad.SaveAsCurrentGame(this.GetSaveMetaData(), saveArgs.Name, new Action<ValueTuple<SaveResult, string>>(this.OnSaveCompleted));
						return;
					case SaveHandler.SaveArgs.SaveMode.QuickSave:
						MBSaveLoad.QuickSaveCurrentGame(this.GetSaveMetaData(), new Action<ValueTuple<SaveResult, string>>(this.OnSaveCompleted));
						return;
					case SaveHandler.SaveArgs.SaveMode.AutoSave:
						MBSaveLoad.AutoSaveCurrentGame(this.GetSaveMetaData(), new Action<ValueTuple<SaveResult, string>>(this.OnSaveCompleted));
						return;
					default:
						return;
					}
					break;
				}
				case SaveHandler.SaveSteps.AwaitingCompletion:
					return;
				}
				this._saveStep++;
			}
		}

		// Token: 0x060013E0 RID: 5088 RVA: 0x0005DB97 File Offset: 0x0005BD97
		private void OnSaveCompleted(ValueTuple<SaveResult, string> result)
		{
			this._saveStep = SaveHandler.SaveSteps.PreSave;
			if (this.SaveArgsQueue.Dequeue().Mode == SaveHandler.SaveArgs.SaveMode.AutoSave)
			{
				this._lastAutoSaveTime = DateTime.Now;
			}
			this.OnSaveEnded(result.Item1 == SaveResult.Success, result.Item2);
		}

		// Token: 0x060013E1 RID: 5089 RVA: 0x0005DBD3 File Offset: 0x0005BDD3
		public void SignalAutoSave()
		{
			this.TryAutoSave(true);
		}

		// Token: 0x060013E2 RID: 5090 RVA: 0x0005DBDC File Offset: 0x0005BDDC
		private void OnSaveStarted()
		{
			Campaign.Current.WaitAsyncTasks();
			CampaignEventDispatcher.Instance.OnSaveStarted();
			MBInformationManager.HideInformations();
		}

		// Token: 0x060013E3 RID: 5091 RVA: 0x0005DBF8 File Offset: 0x0005BDF8
		private void OnSaveEnded(bool isSaveSuccessful, string newSaveGameName)
		{
			ISaveManager sandBoxSaveManager = Campaign.Current.SandBoxManager.SandBoxSaveManager;
			if (sandBoxSaveManager != null)
			{
				sandBoxSaveManager.OnSaveOver(isSaveSuccessful, newSaveGameName);
			}
			CampaignEventDispatcher.Instance.OnSaveOver(isSaveSuccessful, newSaveGameName);
			if (!isSaveSuccessful)
			{
				MBInformationManager.AddQuickInformation(new TextObject("{=u9PPxTNL}Save Error!", null), 0, null, null, "");
			}
		}

		// Token: 0x060013E4 RID: 5092 RVA: 0x0005DC48 File Offset: 0x0005BE48
		private void SetSaveArgs(SaveHandler.SaveArgs.SaveMode saveType, string saveName = null)
		{
			this.SaveArgsQueue.Enqueue(new SaveHandler.SaveArgs(saveType, saveName));
		}

		// Token: 0x060013E5 RID: 5093 RVA: 0x0005DC5C File Offset: 0x0005BE5C
		public void ForceAutoSave()
		{
			if (!Campaign.Current.SandBoxManager.SandBoxSaveManager.IsAutoSaveDisabled())
			{
				this.SetSaveArgs(SaveHandler.SaveArgs.SaveMode.AutoSave, null);
			}
		}

		// Token: 0x060013E6 RID: 5094 RVA: 0x0005DC7C File Offset: 0x0005BE7C
		public CampaignSaveMetaDataArgs GetSaveMetaData()
		{
			List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
			list.Add(new KeyValuePair<string, string>("UniqueGameId", Campaign.Current.UniqueGameId ?? ""));
			list.Add(new KeyValuePair<string, string>("MainHeroLevel", Hero.MainHero.Level.ToString(SaveHandler._invariantCulture)));
			list.Add(new KeyValuePair<string, string>("MainPartyFood", Campaign.Current.MainParty.Food.ToString(SaveHandler._invariantCulture)));
			list.Add(new KeyValuePair<string, string>("MainHeroGold", Hero.MainHero.Gold.ToString(SaveHandler._invariantCulture)));
			list.Add(new KeyValuePair<string, string>("ClanInfluence", Clan.PlayerClan.Influence.ToString(SaveHandler._invariantCulture)));
			list.Add(new KeyValuePair<string, string>("ClanFiefs", Clan.PlayerClan.Settlements.Count.ToString(SaveHandler._invariantCulture)));
			list.Add(new KeyValuePair<string, string>("MainPartyShipCount", Campaign.Current.MainParty.Ships.Count.ToString(SaveHandler._invariantCulture)));
			list.Add(new KeyValuePair<string, string>("MainPartyHealthyMemberCount", Campaign.Current.MainParty.MemberRoster.TotalHealthyCount.ToString(SaveHandler._invariantCulture)));
			list.Add(new KeyValuePair<string, string>("MainPartyPrisonerMemberCount", Campaign.Current.MainParty.PrisonRoster.TotalManCount.ToString(SaveHandler._invariantCulture)));
			list.Add(new KeyValuePair<string, string>("MainPartyWoundedMemberCount", Campaign.Current.MainParty.MemberRoster.TotalWounded.ToString(SaveHandler._invariantCulture)));
			string key = "CharacterName";
			TextObject name = Hero.MainHero.Name;
			list.Add(new KeyValuePair<string, string>(key, (name != null) ? name.ToString() : null));
			list.Add(new KeyValuePair<string, string>("DayLong", Campaign.Current.Models.CampaignTimeModel.CampaignStartTime.ElapsedDaysUntilNow.ToString(SaveHandler._invariantCulture)));
			list.Add(new KeyValuePair<string, string>("ClanBannerCode", Clan.PlayerClan.Banner.Serialize()));
			string key2 = "MainHeroVisual";
			IMainHeroVisualSupplier mainHeroVisualSupplier = this.MainHeroVisualSupplier;
			list.Add(new KeyValuePair<string, string>(key2, ((mainHeroVisualSupplier != null) ? mainHeroVisualSupplier.GetMainHeroVisualCode() : null) ?? string.Empty));
			list.Add(new KeyValuePair<string, string>("IronmanMode", (CampaignOptions.IsIronmanMode ? 1 : 0).ToString()));
			list.Add(new KeyValuePair<string, string>("HealthPercentage", MBMath.ClampInt(Hero.MainHero.HitPoints * 100 / Hero.MainHero.MaxHitPoints, 1, 100).ToString()));
			list.Add(new KeyValuePair<string, string>("NewGameVersion", string.IsNullOrEmpty(Campaign.Current.NewGameVersion) ? string.Empty : Campaign.Current.NewGameVersion));
			List<KeyValuePair<string, string>> list2 = list;
			CampaignEventDispatcher.Instance.CollectMetadataEntries(list2);
			return new CampaignSaveMetaDataArgs((from x in ModuleHelper.GetActiveModules()
			select x.Id).ToArray<string>(), list2.ToArray());
		}

		// Token: 0x04000659 RID: 1625
		private SaveHandler.SaveSteps _saveStep;

		// Token: 0x0400065A RID: 1626
		private static readonly CultureInfo _invariantCulture = CultureInfo.InvariantCulture;

		// Token: 0x0400065C RID: 1628
		private Queue<SaveHandler.SaveArgs> SaveArgsQueue = new Queue<SaveHandler.SaveArgs>();

		// Token: 0x0400065D RID: 1629
		private DateTime _lastAutoSaveTime = DateTime.Now;

		// Token: 0x02000572 RID: 1394
		private readonly struct SaveArgs
		{
			// Token: 0x06005069 RID: 20585 RVA: 0x0018FB87 File Offset: 0x0018DD87
			public SaveArgs(SaveHandler.SaveArgs.SaveMode mode, string name)
			{
				this.Mode = mode;
				this.Name = name;
			}

			// Token: 0x040017C9 RID: 6089
			public readonly SaveHandler.SaveArgs.SaveMode Mode;

			// Token: 0x040017CA RID: 6090
			public readonly string Name;

			// Token: 0x02000905 RID: 2309
			public enum SaveMode
			{
				// Token: 0x040026EC RID: 9964
				SaveAs,
				// Token: 0x040026ED RID: 9965
				QuickSave,
				// Token: 0x040026EE RID: 9966
				AutoSave
			}
		}

		// Token: 0x02000573 RID: 1395
		private enum SaveSteps
		{
			// Token: 0x040017CC RID: 6092
			PreSave,
			// Token: 0x040017CD RID: 6093
			Saving = 2,
			// Token: 0x040017CE RID: 6094
			AwaitingCompletion
		}
	}
}
