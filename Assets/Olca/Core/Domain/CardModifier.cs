using System.Runtime.Serialization;
using System.Collections.Generic;

namespace Olca.Core.Domain
{
    /// <summary>調律付与先の不変条件。未指定の項目は制限しない。</summary>
    public sealed class TuningTargetCondition
    {
        public CardCategory? Category { get; }
        public string SeriesName { get; }
        public ElementType? Element { get; }
        public string DefinitionHash { get; }
        public bool HasRestrictions => Category.HasValue||SeriesName!=null||Element.HasValue||DefinitionHash!=null;
        public TuningTargetCondition(CardCategory? category=null,CardSeries series=null,ElementType? element=null,string definitionHash=null)
        {
            if((category.HasValue&&!System.Enum.IsDefined(typeof(CardCategory),category.Value))||
                (element.HasValue&&!System.Enum.IsDefined(typeof(ElementType),element.Value))||
                (series!=null&&string.IsNullOrWhiteSpace(series.Name))||
                (definitionHash!=null&&(definitionHash.Length!=64||!System.Linq.Enumerable.All(definitionHash,System.Uri.IsHexDigit))))
                throw new System.ArgumentException("調律の対象条件が不正です");
            Category=category;SeriesName=series?.Name;Element=element;DefinitionHash=definitionHash?.ToUpperInvariant();
        }
        public bool Allows(Card card) => card!=null&&(!Category.HasValue||card.Category==Category.Value)&&
            (SeriesName==null||card.Series?.Name==SeriesName)&&(!Element.HasValue||card.Element==Element.Value)&&
            (DefinitionHash==null||CollectionDisplay.DefinitionHash(card.CreateUntunedDefinitionCopy())==DefinitionHash);
    }

    /// <summary>効果ごとの不変な段階定義。欠落段階を上限と推測しない。</summary>
    public sealed class TuningEffectDefinition
    {
        public string Id { get; }
        public int MaxStage { get; }
        public TuningTargetCondition TargetCondition { get; }
        private readonly Dictionary<int, CardModifier> stages;
        public TuningEffectDefinition(string id, int maxStage, IDictionary<int, CardModifier> stages, TuningTargetCondition targetCondition=null)
        {
            Id = id; MaxStage = maxStage; TargetCondition=targetCondition;
            this.stages = new Dictionary<int, CardModifier>();
            if (stages != null) foreach (var pair in stages) this.stages[pair.Key] = pair.Value?.Clone();
        }
        internal IEnumerable<KeyValuePair<int,CardModifier>> PortableStages => System.Linq.Enumerable.Select(stages,p=>new KeyValuePair<int,CardModifier>(p.Key,p.Value?.Clone()));
        public bool TryGetStage(int stage, out CardModifier value)
        {
            bool found = stages.TryGetValue(stage, out var stored);
            value = stored?.Clone();
            return found && value != null;
        }
    }

    /// <summary>調律1回分の付与。効果数にかかわらず総回数へは1回と数える。</summary>
    public sealed class TuningGrantDefinition
    {
        public string Id { get; }
        public int FixedCostAdjustment { get; }
        public bool ZeroCost { get; }
        public TuningTargetCondition TargetCondition { get; }
        private readonly List<TuningEffectDefinition> effects;
        public IReadOnlyList<TuningEffectDefinition> Effects => effects.AsReadOnly();
        public TuningGrantDefinition(string id, IEnumerable<TuningEffectDefinition> effects = null,
            int fixedCostAdjustment = 0, bool zeroCost = false, TuningTargetCondition targetCondition=null)
        {
            Id = id; FixedCostAdjustment = fixedCostAdjustment; ZeroCost = zeroCost; TargetCondition=targetCondition;
            this.effects = effects == null ? new List<TuningEffectDefinition>() : new List<TuningEffectDefinition>(effects);
        }
        public bool Allows(Card card) => (TargetCondition==null||TargetCondition.Allows(card))&&
            System.Linq.Enumerable.All(effects,e=>e==null||e.TargetCondition==null||e.TargetCondition.Allows(card));
    }

    /// <summary>
    /// カード調律による追加効果
    /// アタック+10やファイア+20などの効果を表現
    /// </summary>
    public class CardModifier
    {
        /// <summary>専用のコスト0化効果。基礎コストが0のカードとは区別する。</summary>
        public bool ZeroCost { get; set; }

        /// <summary>定義された調律効果のコスト増減合計。正は増加、負は減少。</summary>
        public int CostAdjustment { get; set; }

        /// <summary>追加ダメージ</summary>
        public int BonusDamage { get; set; }

        /// <summary>ダメージ倍率（1.0 = 等倍）</summary>
        public float DamageMultiplier { get; set; }

        /// <summary>追加効果リスト</summary>
        public List<AdditionalEffect> AdditionalEffects { get; set; }

        /// <summary>属性上書き（nullなら元の属性を使用）</summary>
        public ElementType? ElementOverride { get; set; }

        /// <summary>コスト以外の付与値。再調律時に段階表の評価が必要になる。</summary>
        public bool HasStageDependentValues => BonusDamage != 0 || DamageMultiplier != 1f ||
            ElementOverride.HasValue || (AdditionalEffects != null && AdditionalEffects.Count > 0);

        public CardModifier()
        {
            BonusDamage = 0;
            DamageMultiplier = 1.0f;
            AdditionalEffects = new List<AdditionalEffect>();
            ElementOverride = null;
        }

        /// <summary>
        /// 別の調律効果と合成する
        /// </summary>
        public CardModifier Merge(CardModifier other)
        {
            var merged = Clone();
            if (other == null) return merged;
            merged.BonusDamage += other.BonusDamage;
            merged.ZeroCost |= other.ZeroCost;
            merged.CostAdjustment = checked(merged.CostAdjustment + other.CostAdjustment);
            merged.DamageMultiplier *= other.DamageMultiplier;
            merged.ElementOverride = other.ElementOverride ?? ElementOverride;
            merged.AdditionalEffects.AddRange(other.AdditionalEffects.ConvertAll(effect => effect?.Clone()));

            return merged;
        }

        /// <summary>調律情報と各追加効果を、元カードと共有せず複製する。</summary>
        public CardModifier Clone()
        {
            var copy = (CardModifier)MemberwiseClone();
            copy.AdditionalEffects = AdditionalEffects?.ConvertAll(effect => effect?.Clone());
            return copy;
        }

        /// <summary>
        /// アタック+N を作成
        /// </summary>
        public static CardModifier CreateAttackBonus(int bonus)
        {
            return new CardModifier { BonusDamage = bonus };
        }

        /// <summary>
        /// 属性+N を作成（特定属性にのみ有効）
        /// </summary>
        public static CardModifier CreateElementBonus(ElementType requiredElement, int bonus)
        {
            return new CardModifier
            {
                BonusDamage = bonus,
                // TODO: 属性制限の実装
            };
        }

        /// <summary>
        /// 追加効果（スプレッドガン効果など）を作成
        /// </summary>
        public static CardModifier CreateAdditionalEffect(AdditionalEffectType effectType, int power = 0)
        {
            var modifier = new CardModifier();
            modifier.AdditionalEffects.Add(new AdditionalEffect
            {
                EffectType = effectType,
                Power = power
            });
            return modifier;
        }
    }

    /// <summary>
    /// 追加効果の種類
    /// </summary>
    /// <summary>
    /// 追加効果の種類
    /// </summary>
    public enum AdditionalEffectType
    {
        /// <summary>なし</summary>
        None,

        // ========== 基本的な攻撃効果 ==========
        /// <summary>スプレッド効果（着弾地点から前後1マスに爆風）【ヒット時派生】</summary>
        Spread,

        /// <summary>貫通効果</summary>
        Penetration,

        /// <summary>多段ヒット効果</summary>
        MultiHit,

        // ========== 状態異常（ダメージ時派生） ==========
        /// <summary>状態異常: 麻痺（ダメージを与えた敵を麻痺状態にする）【ダメージ時派生】</summary>
        Paralyze,

        /// <summary>状態異常: 毒（ダメージを与えた敵を毒状態にする）【ダメージ時派生】</summary>
        Poison,

        /// <summary>状態異常: 混乱（ダメージを与えた敵を混乱状態にする）【ダメージ時派生】</summary>
        Confusion,

        /// <summary>状態異常: 盲目（ダメージを与えた敵を盲目状態にする）【ダメージ時派生】</summary>
        Blind,

        // ========== パネル変化（対象のパネルのみ） ==========
        /// <summary>パネル変化: Ice</summary>
        PanelIce,

        /// <summary>パネル変化: Magma</summary>
        PanelMagma,

        /// <summary>パネル変化: Grass</summary>
        PanelGrass,

        /// <summary>パネル変化: Cracked（ヒビ割れ）</summary>
        PanelCracked,

        /// <summary>パネル変化: Hole（穴）</summary>
        PanelHole,

        // ========== パネル変化（画面全体） ==========
        /// <summary>画面全体のパネルをIceに変化</summary>
        PanelIceAll,

        /// <summary>画面全体のパネルをMagmaに変化</summary>
        PanelMagmaAll,

        /// <summary>画面全体のパネルをGrassに変化</summary>
        PanelGrassAll,

        /// <summary>画面全体のパネルをCrackedに変化</summary>
        PanelCrackedAll,

        /// <summary>画面全体のパネルをHoleに変化</summary>
        PanelHoleAll,

        // ========== チェイン効果 ==========
        /// <summary>別のカードを連鎖発動（ChainCardIdで指定されたカードを実行）</summary>
        ChainCard,

        // ========== 遅延効果 ==========
        /// <summary>遅延投擲効果（一定時間後に着弾地点で発動）</summary>
        DelayedProjectile,

        /// <summary>明示した置物を射線の初接触で飛ばす。</summary>
        LaunchObstacleOnLine,

        /// <summary>通常ガードが成立した最初の一回で、正面に貫通波を発射する。</summary>
        GuardCounterWave,

        /// <summary>明示設定した前方置物の一回限りの感知窓。</summary>
        PlaceObstacleSensor
    }

    /// <summary>
    /// 追加効果の詳細
    /// </summary>
    /// <summary>
    /// 追加効果の詳細（派生効果を含む）
    /// </summary>
    [DataContract]
    public class AdditionalEffect
    {
        // 配列も複製し、元定義・加工結果・保存定義の間で変更を共有しない。
        public AdditionalEffect Clone()
        {
            var copy = (AdditionalEffect)MemberwiseClone();
            copy.hitInvincibilityStages = hitInvincibilityStages == null ? null : (bool[])hitInvincibilityStages.Clone();
            return copy;
        }
        private bool[] hitInvincibilityStages;
        /// <summary>多段効果ごとの発生設定。nullはカード共通設定、trueの段だけ指定期間を使用する。</summary>
        [DataMember]
        public bool[] HitInvincibilityStages
        {
            get => hitInvincibilityStages == null ? null : (bool[])hitInvincibilityStages.Clone();
            set => hitInvincibilityStages = value == null ? null : (bool[])value.Clone();
        }
        [DataMember]
        public string PoisonKind { get; set; } = "poison";
        [DataMember]
        public int? PoisonIntervalFrames { get; set; }
        // DataContract の復元では初期化子が走らないため、欠落時だけ従来の毒種を補う。
        [OnDeserializing]
        private void SetDefaults(StreamingContext context) => PoisonKind = "poison";

        internal void ValidateHitInvincibilityStages()
        {
            if (EffectType == AdditionalEffectType.Poison && (string.IsNullOrWhiteSpace(PoisonKind) || PoisonIntervalFrames <= 0 ||
                (PoisonKind != "poison" && !PoisonIntervalFrames.HasValue) || (PoisonIntervalFrames.HasValue && Power < 0)))
                throw new System.ArgumentException("毒種と正の間隔・非負の固定量が必要です");
            if (hitInvincibilityStages == null) return;
            if (EffectType != AdditionalEffectType.MultiHit || hitInvincibilityStages.Length != (HitCount > 0 ? HitCount : 3))
                throw new System.ArgumentException("被弾無敵の段設定は多段効果のヒット数と一致させてください");
        }

        /// <summary>効果の種類</summary>
        [DataMember]
        public AdditionalEffectType EffectType { get; set; }

        /// <summary>効果の威力（ダメージなど）</summary>
        [DataMember]
        public int Power { get; set; }

        /// <summary>効果の持続時間（秒）- 状態異常の場合に使用</summary>
        [DataMember]
        public float Duration { get; set; }

        /// <summary>ヒット回数（多段ヒットの場合）</summary>
        [DataMember]
        public int HitCount { get; set; }

        /// <summary>
        /// 派生効果のトリガータイミング
        /// ヒット時に派生するか、ダメージ時に派生するかを指定
        /// </summary>
        [DataMember]
        public DerivativeTrigger Trigger { get; set; }

        /// <summary>
        /// チェイン発動するカードID
        /// EffectTypeがChainCardの場合に使用
        /// null の場合は自分自身を再発動
        /// </summary>
        [DataMember]
        public string ChainCardId { get; set; }

        // 追加前の定義と同じ JSON を保つため、新しい3項目だけ既定値を省略する。
        [DataMember(EmitDefaultValue = false)]
        public string ImpactObstacleId { get; set; }
        [DataMember(EmitDefaultValue = false)]
        public int CounterGuardFrames { get; set; }
        [DataMember(EmitDefaultValue = false)]
        public int CounterWaveFramesPerCell { get; set; }


        /// <summary>
        /// チェイン効果の発動位置
        /// EffectTypeがChainCardの場合に使用
        /// </summary>
        [DataMember]
        public ChainEffectOrigin EffectOrigin { get; set; }

        /// <summary>
        /// 遅延時間（秒）
        /// EffectTypeがDelayedProjectileの場合に使用
        /// </summary>
        [DataMember]
        public float DelayTime { get; set; }

        /// <summary>
        /// 着弾地点（プレイヤー位置からの相対座標）
        /// EffectTypeがDelayedProjectileの場合に使用
        /// </summary>
        [DataMember]
        public Vector2Int TargetOffset { get; set; }

        /// <summary>
        /// 穴パネルで無効化されるか
        /// EffectTypeがDelayedProjectileの場合に使用
        /// </summary>
        [DataMember]
        public bool CancelOnHole { get; set; }
    }

    /// <summary>
    /// 派生効果のトリガータイミング
    /// </summary>
    public enum DerivativeTrigger
    {
        /// <summary>即座に発動（派生なし）</summary>
        Immediate,

        /// <summary>ヒット時に即座に派生（例: スプレッドガン→爆風）</summary>
        OnHit,

        /// <summary>ダメージを与えた時に即座に派生（例: ポイズンアロー→毒状態）</summary>
        OnDamage,

        /// <summary>行動終了時にヒット条件を満たしていれば派生（例: フレイムボム→全体マグマ化）</summary>
        AfterActionIfHit,

        /// <summary>行動終了時にダメージ条件を満たしていれば派生（例: アイスバースト→氷パネル化）</summary>
        AfterActionIfDamaged
    }

    /// <summary>
    /// チェイン効果の発動位置
    /// </summary>
    public enum ChainEffectOrigin
    {
        /// <summary>プレイヤー位置から発動（例: 三段突き - プレイヤー位置から連続攻撃）</summary>
        PlayerPosition,

        /// <summary>ヒット位置から発動（例: スプレッドガン - 着弾地点から爆風）</summary>
        HitPosition
    }
}
