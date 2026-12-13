using System;
using System.Collections.Generic;

namespace Olca.Core.Domain
{
    /// <summary>
    /// プレイヤーキャラクター
    /// </summary>
    public class PlayerCharacter
    {
        /// <summary>戦闘限定の地形特性。戦闘終了時に解除する。</summary>
        public BattleTerrainState TerrainState { get; }
        public Olca.Core.Logic.Customization.ResolvedCustomizationAbilities DepartureAbilities { get; private set; }
        private bool departureAbilitiesFixed;
        public void SetDepartureAbilities(Olca.Core.Logic.Customization.ResolvedCustomizationAbilities value)
        {
            if(departureAbilitiesFixed||DepartureAbilities!=null)throw new InvalidOperationException("攻略中の装備能力は変更できません");
            DepartureAbilities=value??throw new ArgumentNullException(nameof(value));
        }
        public int RewardQualityBonus=>DepartureAbilities?.RewardQualityBonus??0;
        internal bool CanReplaceOutsideEquipment=>!departureAbilitiesFixed;
        // 外界Sessionだけが可変の装備を差し替える。攻略へ固定済みの個体は解除しない。
        internal void ReplaceOutsideEquipment(Olca.Core.Logic.Customization.ResolvedCustomizationAbilities value)
        {
            if(departureAbilitiesFixed)throw new InvalidOperationException("攻略中の装備能力は変更できません");
            DepartureAbilities=value??throw new ArgumentNullException(nameof(value));
        }
        public AttackMilestoneGrowth AttackGrowth { get; private set; }
        public void SetAttackGrowth(AttackMilestoneGrowth growth)
        {
            if(departureStyleFixed||AttackGrowth!=null)throw new InvalidOperationException("攻略中の節目成長は変更できません");
            AttackGrowth=growth??throw new ArgumentNullException(nameof(growth));
        }
        public DepartureStyleDefinition DepartureStyle { get; private set; } = DepartureStyleDefinition.Basic;
        // 外界Session専用。攻略へ固定済みの個体は解除せず、HP/時計/装備/被弾状態へ触れない。
        internal void ReplaceOutsideStyle(DepartureStyleDefinition style,ElementResistances basic)
        {
            if(departureAbilitiesFixed||style==null||basic==null)throw new InvalidOperationException("外界で変更できる個体と神依定義が必要です");
            DepartureStyle=style;departureStyleFixed=true;BaseElementResistances=basic;
        }
        private bool departureStyleFixed;
        internal void FreezeDepartureState(){departureStyleFixed=true;departureAbilitiesFixed=true;}
        internal Func<ElementType?> BattleElement;
        public ElementType ActiveElement => BattleElement?.Invoke() ?? DepartureStyle.Attack?.Element ?? ElementType.None;
        /// <summary>新規出撃または保存復元時に一度だけ固定する。戦闘中の切替は一時変身が所有する。</summary>
        public void SetDepartureStyle(DepartureStyleDefinition style)
        {
            if (departureStyleFixed) throw new InvalidOperationException("攻略中のスタイルは変更できません");
            DepartureStyle = style ?? throw new ArgumentNullException(nameof(style)); departureStyleFixed = true;
        }

        /// <summary>生成時に指定する基礎耐性。製品値・装備の登録は所有しない。</summary>
        public TimedStatusResistances BaseStatusResistances { get; }
        public TimedStatusResistances StatusResistances => DepartureAbilities?.CombineStatuses(BaseStatusResistances)??BaseStatusResistances;
        public TimedStatusResistances BattleStatusResistances { get; private set; } = TimedStatusResistances.Neutral;
        public TimedStatusResistances ActiveStatusResistances => TimedStatusResistances.Combine(StatusResistances, BattleStatusResistances);
        /// <summary>外部で期間・重複を解決した戦闘中の合算値。既存状態へ遡及しない。</summary>
        public void SetBattleStatusResistances(TimedStatusResistances value)
            => BattleStatusResistances = value ?? throw new ArgumentNullException(nameof(value));
        internal void ClearBattleStatusResistances() => BattleStatusResistances = TimedStatusResistances.Neutral;
        private int ResistStatusFrames(StatusEffectType type, int durationFrames, int sourceResistance = 0)
        {
            if(durationFrames <= 0 || sourceResistance < 0) throw new ArgumentOutOfRangeException(nameof(durationFrames));
            long total=(long)ActiveStatusResistances.Get(type)+sourceResistance;
            return (int)((long)durationFrames*(100-Math.Min(100L,total))/100);
        }

        public ElementResistances BaseElementResistances { get; private set; } = ElementResistances.Neutral;
        public ElementResistances Resistances => DepartureAbilities?.CombineElements(BaseElementResistances)??BaseElementResistances;
        public ElementResistances ActiveResistances => previewTransformationResistances ?? transformationResistances ?? Resistances;
        public bool HasTransformationPreview => previewTransformationResistances != null;
        private ElementResistances previewTransformationResistances;
        internal void SetTransformationPreview(ElementResistances value)
        {
            if (value != null && HasAura) throw new InvalidOperationException("オーラと変身の優先順は未対応です");
            previewTransformationResistances = value;
        }
        public bool HasTransformationDefense => transformationResistances != null;
        /// <summary>確定後に残る戦闘フェーズ数。フレーム数ではない。</summary>
        public const int BaseTransformationPhases = 3;
        // 未指定の安全上限。製品の延長量ではない。
        public const int MaxTransformationPhaseBonus = 97;
        public int RemainingTransformationPhases { get; private set; }
        private ElementResistances transformationResistances;
        private TransformationWeakness transformationWeakness;
        internal Func<bool> IsOnGrass;
        public event Action OnTransformationDefenseEnded;
        public void SetElementResistances(ElementResistances value)
            => BaseElementResistances = value ?? throw new ArgumentNullException(nameof(value));
        // 確定済み変身の被弾状態を開始する。仮選択・取り消しには使用しない。
        public void BeginTransformationDefense(ElementResistances value, ElementType breakElement)
            => BeginTransformationDefense(value, new TransformationWeakness(breakElement));
        public void BeginTransformationDefense(ElementResistances value, TransformationWeakness weakness)
        {
            if (weakness == null) throw new ArgumentNullException(nameof(weakness));
            if (HasAura) throw new InvalidOperationException("オーラと変身の優先順は未対応です");
            transformationResistances = value ?? throw new ArgumentNullException(nameof(value));
            transformationWeakness = weakness;
            RemainingTransformationPhases = BaseTransformationPhases + DepartureStyle.TransformationPhaseBonus;
        }
        internal void AdvanceTransformationPhase()
        {
            if (HasTransformationDefense && --RemainingTransformationPhases == 0)
                EndTransformationDefense();
        }
        public void EndTransformationDefense()
        {
            if (!HasTransformationDefense) return;
            transformationResistances = null;
            RemainingTransformationPhases = 0;
            OnTransformationDefenseEnded?.Invoke();
        }

        private readonly Dictionary<string, TimedPoisonState> poisons = new Dictionary<string, TimedPoisonState>();
        /// <summary>製品の付与元・量・間隔は定義せず、外部指定された毒種を所有する。</summary>
        public void ApplyPoison(string kind, StatusEffect effect, int intervalFrames)
        {
            if (string.IsNullOrWhiteSpace(kind)) throw new ArgumentException("毒種が必要です");
            if (effect == null) throw new ArgumentNullException(nameof(effect));
            effect = effect.WithTargetResistance(ActiveStatusResistances.Poison);
            if (IsDead) return;
            if (!poisons.TryGetValue(kind, out var state)) {
                state = new TimedPoisonState();
                if (frameHp.Active) state.BeginFrame();
                poisons.Add(kind, state);
            }
            state.ApplyPersistent(effect, intervalFrames);
        }
        public IReadOnlyList<StatusEffectSnapshot> InspectStatuses()
        {
            var result=new List<StatusEffectSnapshot>();
            if(IsDead)return result.AsReadOnly();
            var kinds=new List<string>(poisons.Keys);kinds.Sort(StringComparer.Ordinal);
            foreach(var kind in kinds){var value=poisons[kind].Inspect(kind);if(value!=null)result.Add(value);}
            if(IsParalyzed)result.Add(new StatusEffectSnapshot(StatusEffectType.Paralyze,null,ParalysisRemainingFrames,durationFrames:paralysisDisplayFrames));
            if(IsConfused)result.Add(new StatusEffectSnapshot(StatusEffectType.Confusion,null,ConfusionRemainingFrames,durationFrames:confusionDisplayFrames));
            if(IsBlind)result.Add(new StatusEffectSnapshot(StatusEffectType.Blind,null,BlindRemainingFrames,durationFrames:blindnessDisplayFrames));
            return result.AsReadOnly();
        }
        public PlayerPoisonDto[] CapturePoisons()
        {
            var result = new List<PlayerPoisonDto>();
            foreach (var pair in poisons) { var value=pair.Value.Capture(pair.Key); if(value!=null) result.Add(value); }
            result.Sort((a,b)=>StringComparer.Ordinal.Compare(a.Kind,b.Kind));
            return result.ToArray();
        }
        public void RestorePoisons(PlayerPoisonDto[] values)
        {
            if (frameHp.Active) throw new InvalidOperationException("状態更新中は毒を復元できません");
            var restored = new Dictionary<string, TimedPoisonState>();
            foreach (var value in values ?? Array.Empty<PlayerPoisonDto>()) {
                if (value == null) throw new ArgumentException("毒状態が欠落しています");
                value.Validate(); var state=new TimedPoisonState(); state.Restore(value);
                if (restored.ContainsKey(value.Kind)) throw new ArgumentException("毒種が重複しています");
                restored.Add(value.Kind,state);
            }
            poisons.Clear(); foreach(var pair in restored) poisons.Add(pair.Key,pair.Value);
        }
        public void ClearPoisons() { foreach(var state in poisons.Values) state.Clear(); }
        public void ResetPoisonIntervals() { foreach(var state in poisons.Values) state.ResetInterval(); }
        internal bool HasPoisonState { get { foreach(var state in poisons.Values) if(state.IsActive || state.HasPendingApplication) return true; return false; } }
        internal void TickPoisons(int ms, bool logical)
        {
            if (!frameHp.Active) return;
            foreach(var state in poisons.Values) TakePoisonDamage(logical ? state.TickFrame() : state.TickMilliseconds(ms));
        }

        private readonly FrameHpChanges frameHp = new FrameHpChanges();
        private bool frameInvincible, frameStaggered, frameWasStaggered;
        private FrameCountdown staggerTimer;
        public int StaggerDurationFrames { get; }
        public int StaggerRemainingFrames => staggerTimer.Frames;
        public bool IsStaggered => !IsDead && (frameHp.Active ? frameWasStaggered : staggerTimer.IsActive);
        private void StartStagger() { Guard.OnStaggered(); if (StaggerDurationFrames > 0) staggerTimer.SetFrames(StaggerDurationFrames); }
        internal void TickStagger(int ms, bool logical) { if (logical) staggerTimer.TickFrame(); else staggerTimer.Tick(ms); }
        internal void ClearStagger() { staggerTimer.SetFrames(0); frameWasStaggered = false; }
        private FrameCountdown paralysisTimer;
        private int paralysisDisplayFrames;
        private int? pendingParalysisFrames;
        private bool paralysisCarryAcrossBattles,pendingParalysisCarryAcrossBattles;
        private bool paralysisFrameOpen, frameParalyzed, clearParalysisPending, paralysisInterruptPending;
        public int ParalysisRemainingFrames => paralysisTimer.Frames;
        public bool IsParalyzed => !IsDead && (paralysisFrameOpen ? frameParalyzed : paralysisTimer.IsActive);
        public bool IsActionPrevented => IsStaggered || IsParalyzed;
        /// <summary>移動更新前の照会。次frame冒頭と同じ解除優先で判定し、状態や時計は変更しない。</summary>
        internal bool IsMovementPreventedNextFrame => !IsDead && (staggerTimer.IsActive || !clearParalysisPending && (pendingParalysisFrames.HasValue ? pendingParalysisFrames.Value > 0 : paralysisTimer.IsActive));
        internal bool IsParalysisActionPrevented => paralysisFrameOpen?IsParalyzed:!IsDead&&!clearParalysisPending&&(pendingParalysisFrames.HasValue?pendingParalysisFrames.Value>0:paralysisTimer.IsActive);
        internal bool HasParalysisState => paralysisTimer.IsActive || pendingParalysisFrames.HasValue || clearParalysisPending || frameParalyzed;
        /// <summary>外部で確定した有効期間を予約する。付与フレームには行動を中断しない。</summary>
        public void ApplyParalysis(int durationFrames,bool carryAcrossBattles=false)
        {
            int frames=ResistStatusFrames(StatusEffectType.Paralyze,durationFrames);
            if (IsDead || frames==0) return;
            pendingParalysisFrames = frames; pendingParalysisCarryAcrossBattles=carryAcrossBattles;
            // 既存の敵状態処理と同じく、フレーム内の解除予約を再付与で打ち消さない。
            if (!paralysisFrameOpen) clearParalysisPending = false;
        }
        public void ClearParalysis() { if (!HasParalysisState && !paralysisFrameOpen) return; pendingParalysisFrames = null; pendingParalysisCarryAcrossBattles=false; clearParalysisPending = true; }
        private void CommitParalysisChanges()
        {
            if (clearParalysisPending) { paralysisTimer.SetFrames(0); paralysisCarryAcrossBattles=false; paralysisInterruptPending = false; }
            else if (pendingParalysisFrames.HasValue) { paralysisTimer.SetFrames(pendingParalysisFrames.Value); paralysisCarryAcrossBattles=pendingParalysisCarryAcrossBattles; paralysisDisplayFrames=pendingParalysisFrames.Value; paralysisInterruptPending = true; }
            pendingParalysisFrames = null; pendingParalysisCarryAcrossBattles=false; clearParalysisPending = false;
        }
        internal bool BeginParalysisFrame(bool advance)
        {
            if (advance) CommitParalysisChanges();
            paralysisFrameOpen = true; frameParalyzed = paralysisTimer.IsActive;
            bool interrupt = advance && frameParalyzed && paralysisInterruptPending;
            if (advance) paralysisInterruptPending = false;
            // 麻痺が有効化した次フレームに強靭度を削り切る。
            // 通常の削りと同じ終端判定へ集約し、付与/解除しただけのフレームでは中断しない。
            if (interrupt) { framePoiseHit = true; frameForceStagger = true; }
            return interrupt;
        }
        internal void TickParalysis(int ms, bool logical)
        { if (logical) paralysisTimer.TickFrame(); else paralysisTimer.Tick(ms); }
        internal void EndParalysisFrame(bool advance)
        {
            if (IsDead) { ResetParalysis(); return; }
            if (advance) CommitParalysisChanges();
            paralysisFrameOpen = false; frameParalyzed = false;
        }
        internal void ResetParalysis()
        {
            paralysisTimer.SetFrames(0); paralysisCarryAcrossBattles=false; pendingParalysisFrames = null; pendingParalysisCarryAcrossBattles=false;
            paralysisFrameOpen = frameParalyzed = clearParalysisPending = paralysisInterruptPending = false;
        }
        private FrameCountdown confusionTimer;
        private int confusionDisplayFrames;
        private int? pendingConfusionFrames;
        private bool confusionCarryAcrossBattles,pendingConfusionCarryAcrossBattles;
        private bool confusionFrameOpen, frameConfused, clearConfusionPending;
        public int ConfusionRemainingFrames => confusionTimer.Frames;
        public bool IsConfused => !IsDead && (confusionFrameOpen ? frameConfused : confusionTimer.IsActive);
        internal bool HasConfusionState => confusionTimer.IsActive || pendingConfusionFrames.HasValue || clearConfusionPending || frameConfused;
        /// <summary>有効期間と付与時の合算済み耐性を受け取る。製品付与元や探索持越しは追加しない。</summary>
        public void ApplyConfusion(int durationFrames, int durationResistancePercent = 0,bool carryAcrossBattles=false)
        {
            int frames=ResistStatusFrames(StatusEffectType.Confusion,durationFrames,durationResistancePercent);
            if(IsDead || frames==0)return;
            pendingConfusionFrames=frames; pendingConfusionCarryAcrossBattles=carryAcrossBattles;
            if(!confusionFrameOpen)clearConfusionPending=false;
        }
        public void ClearConfusion(){pendingConfusionFrames=null;pendingConfusionCarryAcrossBattles=false;clearConfusionPending=true;}
        private void CommitConfusionChanges()
        {
            if(clearConfusionPending){confusionTimer.SetFrames(0); confusionCarryAcrossBattles=false;}
            else if(pendingConfusionFrames.HasValue){confusionTimer.SetFrames(pendingConfusionFrames.Value); confusionCarryAcrossBattles=pendingConfusionCarryAcrossBattles; confusionDisplayFrames=pendingConfusionFrames.Value;}
            pendingConfusionFrames=null;pendingConfusionCarryAcrossBattles=false;clearConfusionPending=false;
        }
        internal void BeginConfusionFrame(bool advance)
        {if(advance)CommitConfusionChanges();confusionFrameOpen=true;frameConfused=confusionTimer.IsActive;}
        internal void TickConfusion(int ms,bool logical)
        {if(logical)confusionTimer.TickFrame();else confusionTimer.Tick(ms);}
        internal void EndConfusionFrame(bool advance)
        {
            if(IsDead){ResetConfusion(); ResetBlindness();return;}
            if(advance)CommitConfusionChanges();confusionFrameOpen=frameConfused=false;
        }
        internal void ResetConfusion()
        {confusionTimer.SetFrames(0); confusionCarryAcrossBattles=false;pendingConfusionFrames=null;pendingConfusionCarryAcrossBattles=false;confusionFrameOpen=frameConfused=clearConfusionPending=false;}

        private FrameCountdown blindnessTimer;
        private int blindnessDisplayFrames;
        private int? pendingBlindnessFrames;
        private bool blindnessCarryAcrossBattles,pendingBlindnessCarryAcrossBattles;
        private bool blindnessFrameOpen, frameBlind, clearBlindnessPending;
        public int BlindRemainingFrames => blindnessTimer.Frames;
        public bool IsBlind => !IsDead && (blindnessFrameOpen ? frameBlind : blindnessTimer.IsActive);
        internal bool HasBlindnessState => blindnessTimer.IsActive || pendingBlindnessFrames.HasValue || clearBlindnessPending || frameBlind;
        /// <summary>有効期間と付与時の合算済み耐性を受け取る。製品付与元や探索持越しは追加しない。</summary>
        public void ApplyBlindness(int durationFrames, int durationResistancePercent = 0,bool carryAcrossBattles=false)
        {
            int frames=ResistStatusFrames(StatusEffectType.Blind,durationFrames,durationResistancePercent);
            if(IsDead || frames==0)return;
            pendingBlindnessFrames=frames; pendingBlindnessCarryAcrossBattles=carryAcrossBattles;
            if(!blindnessFrameOpen)clearBlindnessPending=false;
        }
        public void ClearBlindness(){pendingBlindnessFrames=null;pendingBlindnessCarryAcrossBattles=false;clearBlindnessPending=true;}
        private void CommitBlindnessChanges()
        {
            if(clearBlindnessPending){blindnessTimer.SetFrames(0); blindnessCarryAcrossBattles=false;}
            else if(pendingBlindnessFrames.HasValue){blindnessTimer.SetFrames(pendingBlindnessFrames.Value); blindnessCarryAcrossBattles=pendingBlindnessCarryAcrossBattles; blindnessDisplayFrames=pendingBlindnessFrames.Value;}
            pendingBlindnessFrames=null;pendingBlindnessCarryAcrossBattles=false;clearBlindnessPending=false;
        }
        internal void BeginBlindnessFrame(bool advance)
        {if(advance)CommitBlindnessChanges();blindnessFrameOpen=true;frameBlind=blindnessTimer.IsActive;}
        internal void TickBlindness(int ms,bool logical)
        {if(logical)blindnessTimer.TickFrame();else blindnessTimer.Tick(ms);}
        internal void EndBlindnessFrame(bool advance)
        {
            if(IsDead){ResetBlindness();return;}
            if(advance)CommitBlindnessChanges();blindnessFrameOpen=frameBlind=false;
        }
        internal void ResetBlindness()
        {blindnessTimer.SetFrames(0); blindnessCarryAcrossBattles=false;pendingBlindnessFrames=null;pendingBlindnessCarryAcrossBattles=false;blindnessFrameOpen=frameBlind=clearBlindnessPending=false;}

        private int pendingInvincibilityMs,pendingOutsideHitInvincibilityMs;
        private bool outsideHitInvincibility;
        private readonly PoiseRecoveryState poiseRecovery = new PoiseRecoveryState();
        /// <summary>保存・戦闘をまたいで保持する外部定義。残り待ち時間は含めない。</summary>
        public int? PoiseRecoveryDefinitionFrames { get; }
        public int? PoiseRecoveryDelayFrames => poiseRecovery.DelayFrames;
        public int PoiseRecoveryRemainingFrames => poiseRecovery.RemainingFrames;
        public void ConfigurePoiseRecovery(int? delayFrames)
        {
            if (accumulatedDamage != 0 || poiseRecovery.RemainingFrames > 0)
                throw new InvalidOperationException("回復待ち定義は戦闘開始状態で指定してください");
            poiseRecovery.Configure(delayFrames);
        }
        internal void TickPoiseRecovery(int ms, bool logical) { if (poiseRecovery.Tick(ms, logical)) accumulatedDamage = 0; }
        internal void ClearPoiseRecovery()
        {
            poiseRecovery.Clear(); poiseRecovery.Configure(PoiseRecoveryDefinitionFrames);
            accumulatedDamage = 0;
        }
        // 外界の確定済み被弾状態だけを復元する。Damage/のけぞり通知を再実行しない。
        internal PlayerHitStateData CaptureHitState()=>CaptureHitStateInternal(false);
        internal PlayerHitStateData CaptureOutsideHitState()=>CaptureHitStateInternal(true);
        private PlayerHitStateData CaptureHitStateInternal(bool allowOutside)
        {
            if(!CanCaptureTimedAilments||IsInvincible&&!(allowOutside&&outsideHitInvincibility)||PoiseRecoveryDelayFrames!=PoiseRecoveryDefinitionFrames)throw new ArgumentException("未確定フレーム/無敵/変更された回復定義は外界退避できません");
            var value=new PlayerHitStateData{AccumulatedDamage=accumulatedDamage,RecoveryUnits=poiseRecovery.RemainingUnits,StaggerUnits=staggerTimer.RemainingUnits};
            if(value.AccumulatedDamage==0&&value.RecoveryUnits==0&&value.StaggerUnits==0)return null;
            value.Validate(poise,StaggerDurationFrames,PoiseRecoveryDefinitionFrames);return value;
        }
        internal void RestoreHitState(PlayerHitStateData value)
        {
            if(!CanCaptureTimedAilments||IsInvincible)throw new ArgumentException("反映途中の被弾状態へ復元できません");
            value?.Validate(poise,StaggerDurationFrames,PoiseRecoveryDefinitionFrames);
            accumulatedDamage=value?.AccumulatedDamage??0;poiseRecovery.RestoreUnits(value?.RecoveryUnits??0);staggerTimer.RestoreUnits(value?.StaggerUnits??0);frameStaggered=frameWasStaggered=false;
        }
        private long framePoiseDamage;
        private bool framePoiseHit, frameForceStagger;
        internal bool HasPendingHpFrame => frameHp.Active;
        internal void BeginHpFrame() { frameHp.Begin(currentHp); foreach(var state in poisons.Values) state.BeginFrame(); protection.BeginFrame(); poiseRecovery.BeginFrame(); frameInvincible = invincibilityTimer.IsActive; frameWasStaggered = staggerTimer.IsActive; frameStaggered = false; pendingInvincibilityMs = pendingOutsideHitInvincibilityMs = 0; framePoiseDamage = 0; framePoiseHit = frameForceStagger = false; }
        internal void CommitHpFrame()
        {
            currentHp = frameHp.Commit(currentHp, maxHp);
            foreach(var state in poisons.Values) { state.EndFrame(); if (IsDead) state.Reset(); }
            if (IsDead) { Guard.Clear(); ClearBattleStatusResistances(); ResetParalysis(); ResetConfusion(); ResetBlindness(); }
            // 集中の付与/解除は終端で確定する。付与フレーム中の攻撃は旧倍率だけを消費する。
            if (IsDead || clearConcentratePending) nextCardMultiplier = 1f;
            else if (pendingConcentrateMultiplier.HasValue) nextCardMultiplier = pendingConcentrateMultiplier.Value;
            pendingConcentrateMultiplier = null; clearConcentratePending = false;
            protection.CommitFrame();
            if (poiseRecovery.CommitFrame()) accumulatedDamage = 0;
            if (framePoiseHit)
            {
                long total = (long)accumulatedDamage + framePoiseDamage;
                if (frameForceStagger || total >= poise)
                {
                    accumulatedDamage = 0;
                    frameStaggered = !IsDead;
                    if (frameStaggered) StartStagger();
                }
                else accumulatedDamage = (int)total;
            }
            framePoiseDamage = 0; framePoiseHit = frameForceStagger = false;
            // 新規付与を当該フレームのTickで消費せず、次フレームへ全期間を渡す。
            // 探索の付与は全HP確定後の生存時だけ。混在時は呼出順によらず汎用所有を維持する。
            int outsideMs=IsDead?0:pendingOutsideHitInvincibilityMs;
            if(pendingInvincibilityMs>0){invincibilityTimer.ExtendMilliseconds(Math.Max(pendingInvincibilityMs,outsideMs));outsideHitInvincibility=false;}
            else if(outsideMs>0&&(!invincibilityTimer.IsActive||outsideHitInvincibility)){invincibilityTimer.ExtendMilliseconds(outsideMs);outsideHitInvincibility=true;}
            if(IsDead&&outsideHitInvincibility){invincibilityTimer.SetFrames(0);outsideHitInvincibility=false;}
            pendingInvincibilityMs=pendingOutsideHitInvincibilityMs=0;
        }
        // Commit後、通知を公開する前に確定済みブレイク結果を読む。判定そのものは共通処理が所有する。
        internal bool DidStaggerAtHpFrameCommit => frameStaggered;
        internal void PublishHpFrame()
        {
            bool changed = frameHp.TakeNotification(out bool died);
            frameHp.PublishPoisonHits();frameHp.PublishHealingHits();
            if (changed) OnHpChanged?.Invoke(currentHp, maxHp);
            bool staggered = frameStaggered; frameStaggered = false;
            if (!IsDead && staggered) OnStaggered?.Invoke();
            if (died) { Guard.Clear(); ClearBattleStatusResistances(); ResetParalysis(); ResetConfusion(); ResetBlindness(); OnDeath?.Invoke(); }
        }
        private int currentHp;
        private readonly int maxHp;
        private readonly int attackPower;
        private readonly float customSpeed;
        private int poise;              // 強靭度（累計ダメージがこれを超えるとのけぞり）
        private int accumulatedDamage;  // 現在行動中の累計ダメージ
        private Vector2Int gridPosition;
        private Vector2Int? temporaryPosition;
        private readonly BattleProtectionState protection = new BattleProtectionState();
        private FrameCountdown invincibilityTimer; // 無敵残り時間（固定精度）
        private float nextCardMultiplier = 1.0f; // 次カード威力倍率（集中バフ）
        private float? pendingConcentrateMultiplier;
        private bool clearConcentratePending;

        // BattleSystemだけが使う、反撃を含む同期ダメージ処理の境界。
        internal event Action OnDamageProcessingStarted;
        internal event Action OnDamageProcessingCompleted;

        /// <summary>現在HP</summary>
        internal bool CanCaptureTimedAilments=>!frameHp.Active&&!paralysisFrameOpen&&!confusionFrameOpen&&!blindnessFrameOpen;
        /// <summary>明示した効果だけ持ち越す。同種の再付与は最新予約の方針、解除予約と死亡は優先する。</summary>
        internal void ReleaseBattleTimedAilments()
        {
            if(IsDead||clearParalysisPending||!(pendingParalysisFrames.HasValue?pendingParalysisCarryAcrossBattles:paralysisCarryAcrossBattles))ResetParalysis();
            if(IsDead||clearConfusionPending||!(pendingConfusionFrames.HasValue?pendingConfusionCarryAcrossBattles:confusionCarryAcrossBattles))ResetConfusion();
            if(IsDead||clearBlindnessPending||!(pendingBlindnessFrames.HasValue?pendingBlindnessCarryAcrossBattles:blindnessCarryAcrossBattles))ResetBlindness();
            paralysisFrameOpen=frameParalyzed=confusionFrameOpen=frameConfused=blindnessFrameOpen=frameBlind=false;
        }
        /// <summary>初回も確定済みraw時計を捕捉する。未確定frameと死亡の拒否は捕捉側で維持する。</summary>
        internal bool CanCaptureOutsideDeparture=>CanCaptureTimedAilments;
        /// <summary>フレーム中を拒否し、付与/解除予約を消費せず捕捉する。</summary>
        public PlayerTimedAilmentsDto CaptureTimedAilments()
        {
            if(!CanCaptureTimedAilments)throw new ArgumentException("未確定フレームの時間状態は捕捉できません");
            var v=new PlayerTimedAilmentsDto{
                Paralysis=new PlayerTimedAilmentDto{RemainingUnits=paralysisTimer.RemainingUnits,DisplayFrames=paralysisDisplayFrames,PendingFrames=pendingParalysisFrames,CarryAcrossBattles=paralysisTimer.IsActive&&paralysisCarryAcrossBattles,PendingCarryAcrossBattles=pendingParalysisFrames.HasValue&&pendingParalysisCarryAcrossBattles,ClearPending=clearParalysisPending,InterruptPending=paralysisInterruptPending},
                Confusion=new PlayerTimedAilmentDto{RemainingUnits=confusionTimer.RemainingUnits,DisplayFrames=confusionDisplayFrames,PendingFrames=pendingConfusionFrames,CarryAcrossBattles=confusionTimer.IsActive&&confusionCarryAcrossBattles,PendingCarryAcrossBattles=pendingConfusionFrames.HasValue&&pendingConfusionCarryAcrossBattles,ClearPending=clearConfusionPending},
                Blindness=new PlayerTimedAilmentDto{RemainingUnits=blindnessTimer.RemainingUnits,DisplayFrames=blindnessDisplayFrames,PendingFrames=pendingBlindnessFrames,CarryAcrossBattles=blindnessTimer.IsActive&&blindnessCarryAcrossBattles,PendingCarryAcrossBattles=pendingBlindnessFrames.HasValue&&pendingBlindnessCarryAcrossBattles,ClearPending=clearBlindnessPending}};
            v.Validate();return v.IsEmpty?null:v;
        }
        /// <summary>保存済みの耐性適用後の値を戻す。再付与・時計進行・中断は行わない。</summary>
        public void RestoreTimedAilments(PlayerTimedAilmentsDto value)
        {
            if(!CanCaptureTimedAilments)throw new ArgumentException("未確定フレームへ時間状態を復元できません");
            value?.Validate();if(IsDead&&value!=null&&!value.IsEmpty)throw new ArgumentException("死亡個体へ時間状態を復元できません");
            ResetParalysis();ResetConfusion();ResetBlindness();paralysisDisplayFrames=confusionDisplayFrames=blindnessDisplayFrames=0;
            if(value==null)return;
            var p=value.Paralysis;paralysisTimer.RestoreUnits(p.RemainingUnits);paralysisDisplayFrames=p.DisplayFrames;pendingParalysisFrames=p.PendingFrames;paralysisCarryAcrossBattles=p.CarryAcrossBattles;pendingParalysisCarryAcrossBattles=p.PendingCarryAcrossBattles;clearParalysisPending=p.ClearPending;paralysisInterruptPending=p.InterruptPending;
            p=value.Confusion;confusionTimer.RestoreUnits(p.RemainingUnits);confusionDisplayFrames=p.DisplayFrames;pendingConfusionFrames=p.PendingFrames;confusionCarryAcrossBattles=p.CarryAcrossBattles;pendingConfusionCarryAcrossBattles=p.PendingCarryAcrossBattles;clearConfusionPending=p.ClearPending;
            p=value.Blindness;blindnessTimer.RestoreUnits(p.RemainingUnits);blindnessDisplayFrames=p.DisplayFrames;pendingBlindnessFrames=p.PendingFrames;blindnessCarryAcrossBattles=p.CarryAcrossBattles;pendingBlindnessCarryAcrossBattles=p.PendingCarryAcrossBattles;clearBlindnessPending=p.ClearPending;
        }

        public int CurrentHp => currentHp;

        /// <summary>最大HP</summary>
        public int MaxHp => maxHp;

        /// <summary>攻撃力</summary>
        public int AttackPower => attackPower;

        /// <summary>カスタムゲージの溜まる速度</summary>
        public float CustomSpeed => customSpeed;

        /// <summary>強靭度（累計ダメージがこれを超えるとのけぞり）</summary>
        public int Poise => poise;

        /// <summary>現在行動中の累計ダメージ</summary>
        public int AccumulatedDamage => accumulatedDamage;

        /// <summary>グリッド上の位置（一時移動中は一時位置を返す）</summary>
        public Vector2Int GridPosition => temporaryPosition ?? gridPosition;

        /// <summary>死亡しているか</summary>
        public bool IsDead => currentHp <= 0;

        /// <summary>HP割合（0.0～1.0）</summary>
        public float HpRatio => maxHp > 0 ? (float)currentHp / maxHp : 0f;

        /// <summary>一時移動中かどうか</summary>
        public bool IsInTemporaryMove => temporaryPosition.HasValue;

        /// <summary>外部の発生元が期間と中断条件を解決する、戦闘限定のガード状態。</summary>
        public BattleGuardState Guard { get; } = new BattleGuardState();

        /// <summary>バリアHP</summary>
        public int BarrierHp => protection.BarrierHp;
        public int? ProtectionRemainingFrames => protection.DisplayRemainingFrames;
        public int? ProtectionDurationFrames => protection.DisplayDurationFrames;

        /// <summary>バリアを持っているか</summary>
        public bool HasBarrier => BarrierHp > 0;
        public int AuraThreshold => protection.AuraThreshold;
        public bool HasAura => AuraThreshold > 0;

        /// <summary>外部指定オーラで現在の防御を置換。期間未指定は時間制限なし。</summary>
        public void SetAura(int threshold, int? durationFrames = null)
        {
            if (threshold > 0 && (HasTransformationDefense || HasTransformationPreview))
                throw new InvalidOperationException("オーラと変身の優先順は未対応です");
            protection.Set(threshold, true, durationFrames);
        }
        internal void TickProtection(int ms, bool logical) => protection.Tick(ms, logical);

        /// <summary>無敵中か</summary>
        public bool IsInvincible => frameHp.Active ? frameInvincible : invincibilityTimer.IsActive;

        /// <summary>残り無敵時間（ミリ秒）</summary>
        public int InvincibleDurationMs => invincibilityTimer.Milliseconds;

        /// <summary>次カード威力倍率（集中バフ）</summary>
        public float NextCardMultiplier => nextCardMultiplier;

        /// <summary>集中バフ中か</summary>
        public bool IsConcentrating => nextCardMultiplier > 1.0f;

        /// <summary>
        /// コンストラクタ（互換性用：位置指定なし）
        /// </summary>
        /// <param name="maxHp">最大HP</param>
        /// <param name="attackPower">攻撃力</param>
        /// <param name="customSpeed">カスタムゲージ速度</param>
        /// <param name="poise">強靭度（デフォルト30）</param>
        public PlayerCharacter(int maxHp, int attackPower = 10, float customSpeed = 1.0f, int poise = 30, int staggerDurationFrames = 0, int? poiseRecoveryDelayFrames = null, TimedStatusResistances statusResistances = null)
            : this(maxHp, Vector2Int.Zero, attackPower, customSpeed, poise, staggerDurationFrames, poiseRecoveryDelayFrames, statusResistances)
        {
        }

        /// <summary>
        /// コンストラクタ（位置指定あり）
        /// </summary>
        /// <param name="maxHp">最大HP</param>
        /// <param name="initialPosition">初期位置</param>
        /// <param name="attackPower">攻撃力</param>
        /// <param name="customSpeed">カスタムゲージ速度</param>
        /// <param name="poise">強靭度（デフォルト30）</param>
        public PlayerCharacter(int maxHp, Vector2Int initialPosition, int attackPower = 10, float customSpeed = 1.0f, int poise = 30, int staggerDurationFrames = 0, int? poiseRecoveryDelayFrames = null, TimedStatusResistances statusResistances = null)
        {
            if (staggerDurationFrames < 0) throw new ArgumentOutOfRangeException(nameof(staggerDurationFrames));
            BaseStatusResistances = statusResistances ?? TimedStatusResistances.Neutral;
            TerrainState=new BattleTerrainState(()=>DepartureAbilities?.Floating??false);
            StaggerDurationFrames = staggerDurationFrames;
            poiseRecovery.Configure(poiseRecoveryDelayFrames);
            PoiseRecoveryDefinitionFrames = poiseRecoveryDelayFrames;
            this.maxHp = maxHp;
            this.currentHp = maxHp;
            this.attackPower = attackPower;
            this.customSpeed = customSpeed;
            this.poise = poise;
            this.accumulatedDamage = 0;
            this.gridPosition = initialPosition;
        }

        /// <summary>
        /// ダメージを受ける
        /// </summary>
        /// <param name="damage">ダメージ量</param>
        /// <summary>
        /// ダメージを受ける
        /// </summary>
        /// <param name="damage">ダメージ量</param>
        /// <param name="forceStagger">強制的にのけぞるか（状態異常による強制のけぞり用）</param>
        /// <param name="affectsPoise">強靭度を削るか。地形などのHPダメージとは独立する。</param>
        /// <param name="poiseDamage">明示した強靭度削り量。nullは旧定義のHPダメージ連動を維持する。</param>
        public void TakeDamage(int damage, bool forceStagger = false, bool affectsPoise = true, ElementType attackElement = ElementType.None, AttackProperty attackProperties = AttackProperty.None, int? poiseDamage = null, int hitStopFrames = 0)
            => TryTakeDamage(damage, forceStagger, affectsPoise, attackElement, attackProperties, poiseDamage, hitStopFrames);

        internal long TotalHitsTaken { get; private set; }
        internal long TotalDamageTaken { get; private set; }

        /// <summary>防御で遮断されなかったヒットだけtrue。付随効果と被弾無敵の判定に使う。</summary>
        public bool TryTakeDamage(int damage, bool forceStagger = false, bool affectsPoise = true, ElementType attackElement = ElementType.None, AttackProperty attackProperties = AttackProperty.None, int? poiseDamage = null, int hitStopFrames = 0)
        {
            if(hitStopFrames<0)throw new ArgumentOutOfRangeException(nameof(hitStopFrames));
            if (poiseDamage < 0) throw new ArgumentOutOfRangeException(nameof(poiseDamage));
            AttackPropertyRules.Validate(attackProperties);
            bool breakTransformation = false;
            OnDamageProcessingStarted?.Invoke();
            try
            {
                if (damage < 0) throw new ArgumentException("ダメージは0以上である必要があります", nameof(damage));

                // 無敵中はダメージ・のけぞりを無効化
                if (frameHp.Active ? frameInvincible : invincibilityTimer.IsActive) return false;

                // ガード通過後だけバリア/オーラへ計上する。防いだヒットは付随効果・弱点受理へ進めない。
                if(Guard.Blocks(damage,attackProperties)){Guard.NotifyBlocked();ReportCombatFeedback(CombatFeedbackKind.Guard);return false;}
                bool grass = attackElement == ElementType.Fire && TerrainState.ReceivesPanelEffects && (IsOnGrass?.Invoke() ?? false);
                bool protectionPresent=HasBarrier||HasAura, wasBreaking=protection.WillBreak;
                // 単独オーラは地形補正だけで閾値を判定し、消滅するヒットも全防御する。
                if (HasAura && protection.Block(damage, grass, attackProperties)) {
                    if(protectionPresent&&!wasBreaking&&(protection.WillBreak||(!HasBarrier&&!HasAura)))RequestHitStop(hitStopFrames);
                    ReportCombatFeedback(CombatFeedbackKind.Immune); return false; }
                int originalDamage = damage;
                int bodyDamage = ActiveResistances.CalculateDamage(damage, attackElement, grass);
                // 本体耐性を耐久計算に使わず地形補正だけで計上し、破壊した一発も全て防ぐ。
                // 元から威力0の状態専用ヒットはバリアを通過する。
                if (HasBarrier && protection.Block(damage, grass, attackProperties)) {
                    if(protectionPresent&&!wasBreaking&&(protection.WillBreak||(!HasBarrier&&!HasAura)))RequestHitStop(hitStopFrames);
                    ReportCombatFeedback(CombatFeedbackKind.BarrierDamage,ElementResistances.Neutral.CalculateDamage(damage,ElementType.None,grass)); return false; }
                if(protectionPresent&&!wasBreaking&&(protection.WillBreak||(!HasBarrier&&!HasAura)))RequestHitStop(hitStopFrames);
                // 完全防御した弱点ヒットでは解除しない。受理したヒットだけ変身中耐性で計算後に解除する。
                breakTransformation = (originalDamage == 0 || bodyDamage > 0) && HasTransformationDefense && transformationWeakness.Matches(attackElement, attackProperties);
                damage = bodyDamage;
                if (originalDamage > 0 && damage == 0) { ReportCombatFeedback(CombatFeedbackKind.Immune); return false; } // 耐性無効は強靭度・付随効果へ進めない。

                TotalHitsTaken++; TotalDamageTaken+=damage;
                if(damage>0)RequestHitStop(hitStopFrames);
                ReportCombatFeedback(CombatFeedbackKind.Damage,damage);
                if (frameHp.Active) frameHp.Damage(damage);
                else
                {
                    currentHp = Math.Max(0, currentHp - damage);
                    if (IsDead) { Guard.Clear(); ClearBattleStatusResistances(); ResetParalysis(); ResetConfusion(); ResetBlindness(); }
                    OnHpChanged?.Invoke(currentHp, maxHp);
                }

                // 明示量はHP軽減と独立。完全無効・バリア完全吸収は上段で拒否する。
                int impact = poiseDamage ?? damage;
                // 明示0では蓄積も閾値判定も更新しない。既存の強制のけぞり指定は維持する。
                if (!IsDead && affectsPoise && (poiseDamage != 0 || forceStagger))
                {
                    poiseRecovery.Hit(impact);
                    if (frameHp.Active)
                    {
                        // 同フレームの全ヒットを受理後、閾値とリセットを一度だけ判定する。
                        framePoiseHit = true;
                        framePoiseDamage += impact;
                        frameForceStagger |= forceStagger;
                    }
                    else
                    {
                        // フレーム外の互換呼び出しは従来の即時判定を維持する。
                        long totalDamage = (long)accumulatedDamage + impact;
                        if (forceStagger || totalDamage >= poise)
                        {
                            accumulatedDamage = 0;
                            StartStagger();
                            OnStaggered?.Invoke();
                        }
                        else accumulatedDamage = (int)totalDamage;
                    }
                }

                if (!frameHp.Active && IsDead)
                {
                    Guard.Clear(); ClearBattleStatusResistances(); ResetParalysis(); ResetConfusion(); ResetBlindness(); OnDeath?.Invoke();
                }
                return true;
            }
            finally
            {
                try { if (breakTransformation) EndTransformationDefense(); }
                finally { OnDamageProcessingCompleted?.Invoke(); }
            }
        }

        /// <summary>拘束障害物の確定量。被弾無敵・防御・強靭度を経由せず、毒のHP1制限も付けない。</summary>
        internal void TakeFallDamage(int damage)=>TakeObstacleDamage(damage);

        internal void TakeObstacleDamage(int damage)
        {
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage));
            if (IsDead || damage == 0) return;
            ReportCombatFeedback(CombatFeedbackKind.Damage,damage);
            if (frameHp.Active) { frameHp.Damage(damage); return; }
            currentHp = Math.Max(0, currentHp - damage);
            OnHpChanged?.Invoke(currentHp, maxHp);
            if (IsDead) { Guard.Clear(); ClearBattleStatusResistances(); ResetParalysis(); ResetConfusion(); ResetBlindness(); OnDeath?.Invoke(); }
        }

        /// <summary>外部の毒更新から受け取る確定量。バリア・強靭度・被弾無敵を経由せずHP1で止める。</summary>
        public void TakePoisonDamage(int damage)
        {
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage));
            if (IsDead) return;
            if (frameHp.Active) { frameHp.Poison(damage,accepted=>ReportCombatFeedback(CombatFeedbackKind.Damage,accepted)); return; }
            int accepted = Math.Min(damage, Math.Max(0, currentHp - 1));
            if (accepted == 0) return;
            currentHp -= accepted;
            ReportCombatFeedback(CombatFeedbackKind.Damage,accepted);
            OnHpChanged?.Invoke(currentHp, maxHp);
        }

        /// <summary>
        /// HPを回復する
        /// </summary>
        /// <param name="amount">回復量</param>
        public void Heal(int amount)
        {
            if (amount < 0) throw new ArgumentException("回復量は0以上である必要があります", nameof(amount));

            if (frameHp.Active) { frameHp.Heal(amount,accepted=>ReportCombatFeedback(CombatFeedbackKind.Healing,accepted)); return; }
            int before=currentHp;currentHp = (int)Math.Min(maxHp, (long)currentHp + amount);
            ReportCombatFeedback(CombatFeedbackKind.Healing,currentHp-before);
            OnHpChanged?.Invoke(currentHp, maxHp);
        }

        /// <summary>
        /// 強靭度の累計ダメージをリセットする
        /// 明示リセット用。通常のカード使用や行動切替では呼び出さない
        /// </summary>
        public void ResetPoiseAccumulation()
        {
            accumulatedDamage = 0;
        }

        /// <summary>
        /// バリアを設定する（上書き）
        /// </summary>
        /// <param name="hp">バリアHP</param>
        public void SetBarrier(int hp, int? durationFrames = null)
        {
            protection.Set(Math.Max(0, hp), false, durationFrames);
            if(HasBarrier)OnBarrierApplied?.Invoke(BarrierHp);
        }

        /// <summary>
        /// 無敵を付与する
        /// </summary>
        /// <param name="durationMs">無敵持続時間（ミリ秒）</param>
        public void SetInvincible(int durationMs)
        {
            if (durationMs <= 0) return;
            if (frameHp.Active) { pendingInvincibilityMs = Math.Max(pendingInvincibilityMs, durationMs); return; }
            invincibilityTimer.ExtendMilliseconds(durationMs);outsideHitInvincibility=false;
        }

        // 試用攻撃から受理された本体ヒットだけが呼ぶ。通常の一時無敵を保存可能にはしない。
        internal bool TryTakeOutsideHit(int damage,ElementType element,int poiseDamage,int invincibilityMs)
        {
            if(!frameHp.Active)throw new InvalidOperationException("探索被弾はHP論理フレーム内で処理してください");
            if(invincibilityMs!=0&&invincibilityMs!=OutsideHitInvincibilityData.TrialDurationMs)throw new ArgumentOutOfRangeException(nameof(invincibilityMs));
            bool accepted=TryTakeDamage(damage,attackElement:element,poiseDamage:poiseDamage);
            if(accepted&&damage>0&&invincibilityMs>0)SetOutsideHitInvincible(invincibilityMs);
            return accepted;
        }
        private void SetOutsideHitInvincible(int durationMs)
        {
            if(durationMs!=OutsideHitInvincibilityData.TrialDurationMs)throw new ArgumentOutOfRangeException(nameof(durationMs));
            if(IsDead||invincibilityTimer.IsActive&&!outsideHitInvincibility)return;
            if(frameHp.Active){pendingOutsideHitInvincibilityMs=Math.Max(pendingOutsideHitInvincibilityMs,durationMs);return;}
            invincibilityTimer.ExtendMilliseconds(durationMs);outsideHitInvincibility=true;
        }
        internal OutsideHitInvincibilityData CaptureOutsideHitInvincibility()
        {
            if(!CanCaptureTimedAilments||invincibilityTimer.IsActive&&!outsideHitInvincibility)throw new ArgumentException("探索起因以外の無敵は退避できません");
            if(!invincibilityTimer.IsActive)return null;
            var value=new OutsideHitInvincibilityData{RemainingUnits=invincibilityTimer.RemainingUnits};value.Validate();return value;
        }
        internal void RestoreOutsideHitInvincibility(OutsideHitInvincibilityData value)
        {
            if(!CanCaptureTimedAilments||IsInvincible)throw new ArgumentException("反映途中の無敵へ復元できません");
            value?.Validate();invincibilityTimer.RestoreUnits(value?.RemainingUnits??0);outsideHitInvincibility=value!=null;pendingOutsideHitInvincibilityMs=0;
        }
        /// <summary>
        /// 無敵時間をカウントダウンする（毎ティック呼び出す）
        /// </summary>
        /// <param name="elapsedMs">経過時間（ミリ秒）</param>
        public void TickInvincible(int elapsedMs)
        {
            invincibilityTimer.Tick(elapsedMs);if(!invincibilityTimer.IsActive)outsideHitInvincibility=false;
        }

        public void TickInvincibleFrame(){invincibilityTimer.TickFrame();if(!invincibilityTimer.IsActive)outsideHitInvincibility=false;}
        // 戦闘限定の無敵と未反映予約を、勝敗通知/保存境界より前に解除する。
        internal void ClearInvincibility()
        {
            invincibilityTimer.SetFrames(0); pendingInvincibilityMs=pendingOutsideHitInvincibilityMs=0;outsideHitInvincibility=false; frameInvincible = false;
        }


        /// <summary>
        /// 集中バフを設定する
        /// </summary>
        /// <param name="multiplier">次カードへの威力倍率</param>
        public void SetConcentrateBuff(float multiplier)
        {
            float value = Math.Max(1.0f, multiplier);
            if (frameHp.Active)
            {
                if (value <= 1f) clearConcentratePending = true;
                else pendingConcentrateMultiplier = value;
                return;
            }
            // フレーム外の旧直接APIは即時設定を維持する。戦闘終了の解除もここを通る。
            nextCardMultiplier = value;
            pendingConcentrateMultiplier = null; clearConcentratePending = false;
        }

        /// <summary>
        /// 集中バフを消費して倍率を取得する（カード使用時に呼ぶ）
        /// </summary>
        /// <returns>威力倍率。バフがない場合は1.0f</returns>
        public float ConsumeConcentrateBuff()
        {
            float val = nextCardMultiplier;
            nextCardMultiplier = 1.0f;
            return val;
        }

        /// <summary>
        /// 強靭度を変更する（バフ・装備などによる変動用）
        /// </summary>
        /// <param name="newPoise">新しい強靭度</param>
        public void SetPoise(int newPoise)
        {
            // 正の最大値を下げたときだけ、残りを最低1にする。変更自体ではのけぞらない。
            // 最大値0を許す既存APIの扱いは維持する。
            if (newPoise > 0 && newPoise < poise)
                accumulatedDamage = Math.Min(accumulatedDamage, newPoise - 1);
            poise = Math.Max(0, newPoise);
        }

        /// <summary>
        /// HPを設定する（デバッグ用）
        /// </summary>
        public void SetHp(int hp)
        {
            currentHp = Math.Max(0, Math.Min(hp, maxHp));
            OnHpChanged?.Invoke(currentHp, maxHp);
        }

        /// <summary>
        /// 位置を移動する
        /// </summary>
        /// <param name="newPosition">新しい位置</param>
        public void MoveTo(Vector2Int newPosition)
        {
            gridPosition = newPosition;
            OnPositionChanged?.Invoke(newPosition);
        }

        /// <summary>
        /// 一時的に指定位置に移動します（元の位置は保持）
        /// </summary>
        /// <param name="position">一時的な移動先</param>
        public void MoveTemporarily(Vector2Int position)
        {
            if (temporaryPosition.HasValue)
                throw new InvalidOperationException("既に一時移動中です");

            temporaryPosition = position;
            OnPositionChanged?.Invoke(GridPosition);
        }

        /// <summary>
        /// 一時移動を解除し、元の位置に戻ります
        /// </summary>
        public void ReturnToOriginalPosition()
        {
            if (!temporaryPosition.HasValue)
                throw new InvalidOperationException("一時移動中ではありません");

            temporaryPosition = null;
            OnPositionChanged?.Invoke(GridPosition);
        }

        /// <summary>
        /// 論理位置（敵の移動判定用）を取得
        /// </summary>
        public Vector2Int GetLogicalPosition() => gridPosition;

        /// <summary>
        /// HP変更時のイベント
        /// </summary>
        /// <summary>明示設定のある攻撃が本体命中または防御解除を成立させた通知。</summary>
        public event Action<int> OnHitStopRequested;
        private void RequestHitStop(int frames) { if(frames>0)OnHitStopRequested?.Invoke(frames); }
        public event Action<CombatFeedback> OnCombatFeedback;
        private void ReportCombatFeedback(CombatFeedbackKind kind,int amount=0)
        { if((kind==CombatFeedbackKind.Damage||kind==CombatFeedbackKind.Healing)&&amount<=0)return;OnCombatFeedback?.Invoke(new CombatFeedback(kind,amount)); }

        /// <summary>実際の防御付与の表示通知。防御量・寿命や保存を所有しない。</summary>
        public event Action<int> OnBarrierApplied;
        public event Action<int, int> OnHpChanged; // (currentHp, maxHp)

        /// <summary>
        /// 死亡時のイベント
        /// </summary>
        public event Action OnDeath;

        /// <summary>
        /// のけぞり時のイベント（カード効果の中断に使用）
        /// </summary>
        public event Action OnStaggered;

        /// <summary>
        /// 位置変更時のイベント
        /// </summary>
        public event Action<Vector2Int> OnPositionChanged;
    }
    /// <summary>論理フレーム内のHP変化。全参加者の確定と通知を分離する。</summary>
    internal sealed class FrameHpChanges
    {
        public bool Active { get; private set; }
        private int initialHp;
        private long damage, healing, poison;
        private bool touched, notify, died;
        private readonly List<(int Amount, Action<int> Notify)> poisonHits = new List<(int, Action<int>)>();
        private readonly List<(int Amount, Action<int> Notify)> acceptedPoisonHits = new List<(int, Action<int>)>();
        public void Begin(int hp)
        {
            if (Active) throw new InvalidOperationException("HPフレームが既に開始されています");
            initialHp = hp; damage = healing = poison = 0; touched = notify = died = false; Active = true;
            poisonHits.Clear(); acceptedPoisonHits.Clear();healingHits.Clear();acceptedHealingHits.Clear();damageHits.Clear();
        }
        private readonly List<(int Amount, Action Lethal)> damageHits = new List<(int, Action)>();
        public void Damage(int amount, Action onLethal = null)
        { damage += amount; touched = true; damageHits.Add((amount, onLethal)); }
        private readonly List<(int Amount,Action<int> Notify)> healingHits=new List<(int,Action<int>)>();
        private readonly List<(int Amount,Action<int> Notify)> acceptedHealingHits=new List<(int,Action<int>)>();
        public void Heal(int amount,Action<int> notifyHit=null) { healing += amount; touched = true;healingHits.Add((amount,notifyHit)); }
        public void PublishHealingHits()
        {var hits=acceptedHealingHits.ToArray();acceptedHealingHits.Clear();foreach(var hit in hits)hit.Notify?.Invoke(hit.Amount);}
        public void Poison(int amount, Action<int> notifyHit = null)
        {
            // 後から入る同フレーム回復も含め、受理量と通知を終端まで確定しない。
            poison += amount;
            poisonHits.Add((amount, notifyHit));
        }
        public void PublishPoisonHits()
        {
            var hits = acceptedPoisonHits.ToArray(); acceptedPoisonHits.Clear();
            foreach (var hit in hits) hit.Notify?.Invoke(hit.Amount);
        }
        public int Commit(int hp, int maxHp)
        {
            if (!Active) return hp;
            Active = false;
            long healedHp = (long)initialHp + healing;
            long acceptedPoison = Math.Min(poison, Math.Max(0L, healedHp - 1));
            notify = touched || acceptedPoison > 0;
            long remaining = acceptedPoison;
            foreach (var hit in poisonHits)
            {
                int accepted = (int)Math.Min(hit.Amount, remaining); remaining -= accepted;
                if (accepted > 0 && hit.Notify != null) acceptedPoisonHits.Add((accepted, hit.Notify));
            }
            poisonHits.Clear();
            // 満タンを超える回復は表示量へ足さない。同フレームのダメージと受理毒による空きは含める。
            long recovery=Math.Min(healing,Math.Max(0L,(long)maxHp-initialHp+damage+acceptedPoison));
            foreach(var hit in healingHits){int accepted=(int)Math.Min(hit.Amount,recovery);recovery-=accepted;if(accepted>0&&hit.Notify!=null)acceptedHealingHits.Add((accepted,hit.Notify));}
            healingHits.Clear();
            // 毒だけではHP1を割らず、通常ダメージはその下限とは独立して死亡させ得る。
            int result = (int)Math.Max(0L, Math.Min(maxHp, healedHp - acceptedPoison - damage));
            died = initialHp > 0 && result == 0;
            // HP確定式を変えず、回復/受理毒を含む死亡境界を最初に越えた通常ヒットを捕捉する。
            if (died) {
                long cumulative = 0, lethalHp = healedHp - acceptedPoison;
                foreach (var hit in damageHits) {
                    cumulative += hit.Amount;
                    if (hit.Amount > 0 && cumulative >= lethalHp) { hit.Lethal?.Invoke(); break; }
                }
            }
            damageHits.Clear();
            return result;
        }
        public bool TakeNotification(out bool death)
        { death = died; bool result = notify; notify = died = false; return result; }
    }

}

namespace Olca.Core.Domain
{
    public enum CombatFeedbackKind { Damage, Healing, Immune, Guard, BarrierDamage }
    /// <summary>HPのフレーム集計とは別の、個々の攻撃/回復による表示通知。</summary>
    public readonly struct CombatFeedback
    {
        public CombatFeedbackKind Kind {get;}
        public int Amount {get;}
        public CombatFeedback(CombatFeedbackKind kind,int amount=0)
        {
            if(!System.Enum.IsDefined(typeof(CombatFeedbackKind),kind))throw new System.ArgumentOutOfRangeException(nameof(kind));
            if(amount<0)throw new System.ArgumentOutOfRangeException(nameof(amount));Kind=kind;Amount=amount;
        }
    }
}
