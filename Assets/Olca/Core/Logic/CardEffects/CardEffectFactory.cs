using System;
using System.Collections.Generic;
using Olca.Core.Domain;
using Olca.Core.Logic.Battle;
using Olca.Core.Logic.CardEffects.Effects;

namespace Olca.Core.Logic.CardEffects
{
    /// <summary>
    /// カード効果のファクトリ
    /// カードIDから対応する効果を生成
    /// </summary>
    public class CardEffectFactory
    {
        private static readonly Dictionary<string, Func<ICardEffect>> staticEffectCreators
            = new Dictionary<string, Func<ICardEffect>>();

        private readonly Dictionary<string, Func<ICardEffect>> effectCreators;

        public CardEffectFactory()
        {
            effectCreators = new Dictionary<string, Func<ICardEffect>>();
        }

        /// <summary>
        /// カード効果を登録
        /// </summary>
        public void RegisterEffect(string cardId, Func<ICardEffect> creator)
        {
            if (string.IsNullOrEmpty(cardId))
                throw new ArgumentException("カードIDが無効です", nameof(cardId));
            if (creator == null)
                throw new ArgumentNullException(nameof(creator));

            effectCreators[cardId] = creator;
        }

        /// <summary>
        /// カード効果を生成
        /// </summary>
        public ICardEffect CreateEffect(string cardId)
        {
            if (effectCreators.TryGetValue(cardId, out var creator))
            {
                return creator();
            }

            // 登録されていない場合はデフォルト効果（何もしない）
            return new NullEffect();
        }

        /// <summary>
        /// staticメソッド: カード効果を登録
        /// </summary>
        public static void RegisterEffectStatic(string cardId, Func<ICardEffect> creator)
        {
            if (string.IsNullOrEmpty(cardId))
                throw new ArgumentException("カードIDが無効です", nameof(cardId));
            if (creator == null)
                throw new ArgumentNullException(nameof(creator));

            staticEffectCreators[cardId] = creator;
        }

        /// <summary>
        /// staticメソッド: カードから効果を生成
        /// </summary>
        /// <summary>
        /// staticメソッド: カードから効果を生成
        /// </summary>
        /// <summary>
        /// staticメソッド: カードから効果を生成
        /// CardMasterの情報に基づいて適切な効果クラスを自動生成
        /// </summary>
        // コードカタログの旧保存はTargetType.Singleを保持しているため、値/hashを変えず
        // 既存2種の既定効果だけを、明記された前方1マスへ接続する。明示範囲は優先する。
        private static DamageTargetType ResolveAttackTarget(Card card)
        {
            if (card.TargetType == DamageTargetType.Single && card.Series == CardSeries.Sword &&
                (card.Id == "sword" || card.Id == "fire_sword"))
                return DamageTargetType.FrontTile;
            return card.TargetType;
        }

        private sealed class GuardCounterWaveEffect : ICardEffect
        {
            private readonly int power, guardFrames, framesPerCell;
            internal GuardCounterWaveEffect(int power, int guardFrames, int framesPerCell)
            { this.power = power; this.guardFrames = guardFrames; this.framesPerCell = framesPerCell; }

            public void Execute(BattleContext context)
            {
                if (context.EnemySource != null || context.Player.IsDead || context.Battle.IsGameOver) return;
                var expiry = DelayedEffect.InFrames(DelayedEffectType.Recovery, guardFrames);
                expiry.ExecuteAction = context.Player.Guard.ArmSingleResponse(() => Launch(context));
                context.Battle.DelayedEffects.RegisterDelayedEffect(expiry);
            }

            private void Launch(BattleContext context)
            {
                var origin = context.Player.GetLogicalPosition();
                int direction = context.ForwardX;
                if ((direction != 1 && direction != -1) || !context.Field.IsInBounds(origin)) return;
                int count = direction == 1 ? BattleField.GRID_WIDTH - 1 - origin.X : origin.X;
                if (count == 0) return;
                var wave = DelayedEffect.InFrames(DelayedEffectType.Projectile, count * framesPerCell);
                wave.TargetPosition = new Vector2Int(origin.X + direction * count, origin.Y);
                var hit = new HashSet<Enemy>();
                int visited = 0;
                wave.OnAdvanced = effect => {
                    int reached = (int)Math.Min(count, effect.ElapsedDisplayFrames / framesPerCell);
                    while (visited < reached)
                    {
                        var tile = new Vector2Int(origin.X + (++visited) * direction, origin.Y);
                        foreach (var enemy in context.Enemies)
                            if (!enemy.IsDead && enemy.GetLogicalPosition() == tile && hit.Add(enemy))
                                enemy.TakeDamage(power, ElementType.None, poiseDamage: 0);
                    }
                };
                context.Battle.DelayedEffects.RegisterDelayedEffect(wave);
            }
        }

        private sealed class ConfiguredObstacleSensorEffect : ICardEffect
        {
            private readonly string obstacleId;
            private readonly int hp, power, hitStopFrames;
            private readonly ObstacleEffect.SensorWindow window;

            internal ConfiguredObstacleSensorEffect(AdditionalEffect effect, int hitStopFrames)
            {
                // 効果種で識別する版付きの引数。旧マスター/保存にフィールドを追加しない。
                // ChainCardId: sensor-v1|置物ID|耐久|起動f|設置寿命f|攻撃窓f|射線長
                var parts = effect.ChainCardId?.Split('|');
                bool Number(string value, out int result) => int.TryParse(value,
                    System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out result);
                if (parts == null || parts.Length != 7 || parts[0] != "sensor-v1" ||
                    string.IsNullOrWhiteSpace(parts[1]) || parts[1] != parts[1].Trim() ||
                    !Number(parts[2], out hp) || hp <= 0 || !Number(parts[3], out var arming) ||
                    !Number(parts[4], out var lifetime) || !Number(parts[5], out var attack) ||
                    !Number(parts[6], out var range) || range >= BattleField.GRID_WIDTH)
                    throw new ArgumentException("置物感知の版または引数が不正です");
                obstacleId = parts[1];
                power = effect.Power;
                this.hitStopFrames = hitStopFrames;
                window = new ObstacleEffect.SensorWindow(arming, lifetime, attack, range);
            }

            public void Execute(BattleContext context)
            {
                var card = context.UsedCard;
                new ObstacleEffect(new Vector2Int(context.ForwardX, 0), hp, obstacleId, window,
                    (_, target) => target.TakeDamage(power, card.Element, card.Properties,
                        card.PoiseDamage, card.HitInvincibilityMs, hitStopFrames, context.Influence))
                    .Execute(context);
            }
        }

        public static ICardEffect CreateEffect(Card card) => CreateEffect(card, 0);
        public static ICardEffect CreateEffect(Card card, int hitStopFrames)
        {
            if (card == null) return new NullEffect();
            if(card.AttackPowerBasisPoints!=0)throw new NotSupportedException("使用者攻撃力の明示解決が必要です");

            if (card.Modifier.AdditionalEffects.Exists(e => e?.EffectType == AdditionalEffectType.PlaceObstacleSensor))
            {
                var configured = card.Modifier.AdditionalEffects;
                if (configured.Count != 1 || configured[0].Trigger != DerivativeTrigger.Immediate ||
                    configured[0].Power <= 0 || card.Category != CardCategory.Attack ||
                    TrialInitialCardDefinitions.IsId(card.Id) || card.MoveMotionTime > 0 || card.AttackMotionTime > 0)
                    throw new ArgumentException("置物感知は単独の即時攻撃効果として正の威力と設定を必要とします");
                return new ConfiguredObstacleSensorEffect(configured[0], hitStopFrames);
            }

            if (card.Modifier.AdditionalEffects.Exists(e => e?.EffectType == AdditionalEffectType.GuardCounterWave))
            {
                var configured = card.Modifier.AdditionalEffects;
                var wave = configured[0];
                if (configured.Count != 1 || wave.Trigger != DerivativeTrigger.Immediate ||
                    wave.Power <= 0 || wave.CounterGuardFrames <= 0 || wave.CounterWaveFramesPerCell <= 0 ||
                    wave.CounterWaveFramesPerCell > int.MaxValue / BattleField.GRID_WIDTH ||
                    card.Category != CardCategory.Defense || TrialInitialCardDefinitions.IsId(card.Id) ||
                    card.MoveMotionTime > 0 || card.AttackMotionTime > 0)
                    throw new ArgumentException("ガード反撃波は単独の防御効果として正の威力・構え時間・セル間隔を設定してください");
                return new GuardCounterWaveEffect(wave.Power, wave.CounterGuardFrames, wave.CounterWaveFramesPerCell);
            }

            if (card.Modifier.AdditionalEffects.Exists(e => e?.EffectType == AdditionalEffectType.LaunchObstacleOnLine))
            {
                var configured = card.Modifier.AdditionalEffects;
                if (configured.Count != 1 || configured[0].Trigger != DerivativeTrigger.Immediate ||
                    configured[0].Power <= 0 || string.IsNullOrWhiteSpace(configured[0].ImpactObstacleId) ||
                    card.Category != CardCategory.Attack || TrialInitialCardDefinitions.IsId(card.Id) ||
                    card.MoveMotionTime > 0 || card.AttackMotionTime > 0)
                    throw new ArgumentException("置物射出は単独の即時攻撃効果として対象IDと正の衝突威力を設定してください");
                return new ModifiableCardEffect(ResolveAttackTarget(card), hitStopFrames: hitStopFrames);
            }

            if(TrialInitialCardDefinitions.IsId(card.Id)){
                if(!TrialInitialCardDefinitions.IsResolved(card))throw new NotSupportedException("試用初期カードには登録定義由来の使用者解決copyが必要です");
                return new ModifiableCardEffect(card.Id, hitStopFrames);
            }

            // 一時移動カードの判定（モーション時間が設定されている）
            if (card.MoveMotionTime > 0 || card.AttackMotionTime > 0)
            {
                return CreateTemporaryMoveEffect(card);
            }

            // 登録済みの効果を検索（カスタム効果用）
            if (staticEffectCreators.TryGetValue(card.Id, out var creator))
            {
                return creator();
            }

            // カテゴリに基づくデフォルト効果
            // ModifiableCardEffectを使用することで、調律効果（Modifier）が自動的に適用される
            switch (card.Category)
            {
                case CardCategory.Attack:
                    // 攻撃カードは ModifiableCardEffect を使用
                    // CardMasterの TargetType に基づいて攻撃範囲を決定
                    // Modifier の追加効果（スプレッド、貫通、多段ヒット等）が自動適用される
                    return new ModifiableCardEffect(ResolveAttackTarget(card), productBomb:
                        card.Id == "bomb" && card.Series == CardSeries.Bomb && card.TargetType == DamageTargetType.Single &&
                        !card.Modifier.AdditionalEffects.Exists(e => e.EffectType == AdditionalEffectType.DelayedProjectile), hitStopFrames: hitStopFrames);

                case CardCategory.Defense:
                    // 明示された小カテゴリを優先し、未指定の旧定義だけID判定を維持する。
                    if (card.SubCategory == CardSubCategory.Barrier ||
                        (card.SubCategory == CardSubCategory.None && card.Id.StartsWith("barrier", StringComparison.OrdinalIgnoreCase)))
                        return new BarrierEffect(card.Power > 0 ? card.Power : 20);
                    // それ以外の防御カードはHealEffect（回復）
                    return new HealEffect(card.Power);

                case CardCategory.Field:
                    // フィールド操作カードも ModifiableCardEffect で対応
                    // パネル変化は AdditionalEffect (PanelIce, PanelMagma等) で指定
                    return new ModifiableCardEffect(card.TargetType);

                case CardCategory.Support:
                    // 集中カード（IDが"concentrate"で始まる）はConcentrateEffectを使用
                    if (card.SubCategory == CardSubCategory.Concentrate ||
                        (card.SubCategory == CardSubCategory.None && card.Id.StartsWith("concentrate", StringComparison.OrdinalIgnoreCase)))
                    {
                        float mult = card.Power > 0 ? 1.0f + card.Power / 100.0f : 1.5f;
                        return new ConcentrateEffect(mult);
                    }
                    // それ以外のサポートカードは調律用（何もしない）
                    return new NullEffect();

                default:
                    return new NullEffect();
            }
        }

        /// <summary>
        /// 何もしない効果（デフォルト）
        /// </summary>

        /// <summary>
        /// 一時移動カード効果を生成
        /// EffectClassNameの形式: "TemporaryMove_Direction_Distance"
        /// 例: "TemporaryMove_Right_2" → 右に2マス一時移動して攻撃
        /// </summary>
        /// <summary>
        /// 一時移動カード効果を生成
        /// CardMasterの MoveDirection と MoveDistance フィールドを使用
        /// </summary>
        private static ICardEffect CreateTemporaryMoveEffect(Card card)
        {
            // CardMasterから方向と距離を取得
            Vector2Int direction = ParseDirection(card.MoveDirection ?? "Right");
            int distance = card.MoveDistance > 0 ? card.MoveDistance : 1;

            return new TemporaryMoveAttackEffect(
                direction: direction,
                distance: distance,
                moveMotionTime: card.MoveMotionTime,
                attackMotionTime: card.AttackMotionTime,
                penetrationMode: card.PenetrationMode
            );
        }

        /// <summary>
        /// 方向文字列をVector2Intに変換
        /// </summary>
        private static Vector2Int ParseDirection(string directionStr)
        {
            switch (directionStr.ToUpper())
            {
                case "RIGHT":
                    return new Vector2Int(1, 0);
                case "LEFT":
                    return new Vector2Int(-1, 0);
                case "UP":
                    return new Vector2Int(0, 1);
                case "DOWN":
                    return new Vector2Int(0, -1);
                default:
                    return new Vector2Int(1, 0); // デフォルトは右
            }
        }

        /// <summary>
        /// パネル種類文字列をPanelTypeに変換
        /// </summary>
        private static PanelType ParsePanelType(string panelTypeStr)
        {
            if (string.IsNullOrEmpty(panelTypeStr))
                return PanelType.Normal;

            switch (panelTypeStr.ToUpper())
            {
                case "ICE":
                    return PanelType.Ice;
                case "GRASS":
                    return PanelType.Grass;
                case "MAGMA":
                    return PanelType.Magma;
                case "CRACKED":
                    return PanelType.Cracked;
                case "HOLE":
                    return PanelType.Hole;
                default:
                    return PanelType.Normal;
            }
        }

        private class NullEffect : ICardEffect
        {
            public void Execute(BattleContext context)
            {
                // 何もしない
            }
        }
    }
}
