using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Olca.Core.Interfaces;
using Olca.Core.Domain;
using Olca.Core.Logic.Battle;

namespace Olca.Core.Logic.CardEffects.Effects
{
    /// <summary>
    /// 調律効果に対応した汎用ダメージ効果
    /// Modifierの追加効果（スプレッド、貫通、多段ヒット等）を自動的に適用する
    /// </summary>
    /// <summary>
    /// 調律効果に対応した汎用カード効果
    /// Modifierの追加効果（スプレッド、貫通、多段ヒット、パネル変化等）を自動的に適用する
    /// 攻撃カードとフィールド操作カードの両方で使用可能
    /// </summary>
    public class ModifiableCardEffect : ICardEffect, IAsyncCardEffect
    {
        private readonly DamageTargetType baseTargetType;

        private readonly string trialInitialId;
        internal ModifiableCardEffect(string trialId,int hitStopFrames=0):this(DamageTargetType.Single,hitStopFrames:hitStopFrames){
            if(!TrialInitialCardDefinitions.IsId(trialId))throw new ArgumentException("試用初期カードIDが必要です");trialInitialId=trialId;
        }
        private readonly int hitStopFrames;
        private readonly bool productBomb;
        private readonly Vector2Int? explosionCenter;
        public ModifiableCardEffect(DamageTargetType targetType = DamageTargetType.Single, bool productBomb = false, int hitStopFrames = 0)
        {
            if(hitStopFrames<0)throw new ArgumentOutOfRangeException(nameof(hitStopFrames));
            this.hitStopFrames=hitStopFrames;
            this.baseTargetType = targetType; this.productBomb = productBomb;
        }

        /// <summary>
        /// 使用動作を待機する。指定された派生前後隙は追跡し、発射済み投擲は独立して進行する。
        /// </summary>
        public FrameTask ExecuteAsync(BattleContext context, CancellationToken ct) => ExecuteAsync(context, ct, true);
        internal async FrameTask ExecuteAsync(BattleContext context, CancellationToken ct, bool includeTimings)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            ct.ThrowIfCancellationRequested();
            var card = context.UsedCard;
            foreach (var effect in card.Modifier.AdditionalEffects) effect?.ValidateHitInvincibilityStages();
            bool effectResolved = false;
            try
            {
                if (includeTimings && !card.IsInstantEffect) {
                    if (card.StartupFrames.HasValue) await context.Battle.WaitForActionFramesAsync(card.StartupFrames.Value, ct);
                    else if (card.StartupTime > 0) await context.Battle.WaitForActionAsync(card.StartupTime, ct);
                }

                ct.ThrowIfCancellationRequested();
                ExecuteCardEffect(context);
                effectResolved = true;

                if (includeTimings && !card.IsInstantEffect) {
                    if (card.ExtendRecoveryDuringDerivative) await context.WaitForDerivativesAsync(ct);
                    if (card.RecoveryFrames.HasValue) await context.Battle.WaitForActionFramesAsync(card.RecoveryFrames.Value, ct);
                    else if (card.RecoveryTime > 0) await context.Battle.WaitForActionAsync(card.RecoveryTime, ct);
                }
            }
            catch (OperationCanceledException) when (effectResolved)
            {
                // 発動後は使用済み。後隙の中断で適用済み効果を取り消したり再使用させない。
            }
        }

        private static DelayedEffect CreateTimingDelay(DelayedEffectType type, int? frames, float seconds)
            => frames.HasValue ? DelayedEffect.InFrames(type, frames.Value) : new DelayedEffect(type, (int)(seconds * 1000f));

        public void Execute(BattleContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            var card = context.UsedCard;
            foreach (var effect in card.Modifier.AdditionalEffects) effect?.ValidateHitInvincibilityStages();
            if (card.IsInstantEffect) { ExecuteCardEffect(context); return; }
            void Resolve()
            {
                ExecuteCardEffect(context);
                if (card.RecoveryFrames.HasValue ? card.RecoveryFrames.Value > 0 : card.RecoveryTime > 0) {
                    var recovery = CreateTimingDelay(DelayedEffectType.Recovery, card.RecoveryFrames, card.RecoveryTime);
                    recovery.ExecuteAction = () => { };
                    context.RegisterActionDelay(recovery);
                }
            }
            if (card.StartupFrames.HasValue ? card.StartupFrames.Value > 0 : card.StartupTime > 0) {
                var startup = CreateTimingDelay(DelayedEffectType.Startup, card.StartupFrames, card.StartupTime);
                startup.ExecuteAction = Resolve;
                context.RegisterActionDelay(startup);
            } else Resolve();
        }

        private ModifiableCardEffect(Vector2Int center,int hitStopFrames)
        {
            baseTargetType = DamageTargetType.All; explosionCenter = center;this.hitStopFrames=hitStopFrames;
        }
        private void RegisterProductBomb(BattleContext context)
        {
            var origin = context.GetEffectivePlayerPosition();
            var target = new Vector2Int(origin.X + 3 * context.ForwardX, origin.Y);
            // 投擲物そのものは無害。既存Powerは着弾時の3マス爆風へ一度だけ渡す。
            var delayed = new Battle.DelayedEffect(1500, target, true) { SourcePosition = origin, BlastRadius = 1, ProjectileVisualKey = context.ProjectileVisualKey };
            delayed.ExecuteAction = () => {
                if (!context.Field.IsInBounds(target)) return;
                var blastContext = context.ForCard(context.UsedCard); blastContext.TemporaryPlayerPosition = target;
                new ModifiableCardEffect(target,hitStopFrames).ExecuteCardEffect(blastContext);
                for (int x = target.X - 1; x <= target.X + 1; x++) {
                    var position = new Vector2Int(x, target.Y);
                    if (!context.Field.IsInBounds(position)) continue;
                    var obstacle = context.Field.GetObstacle(position);
                    if (obstacle == null) continue;
                    obstacle.TakeDamage(context.UsedCard.GetFinalPower());
                    if (obstacle.IsDestroyed) context.Field.RemoveObstacle(position);
                }
            };
            context.Battle.DelayedEffects.RegisterDelayedEffect(delayed);
        }

        /// <summary>発動開始時に固定する予告範囲。カード自身の既存対象/調律を使い、時間は生成しない。</summary>
        internal System.Collections.Generic.IEnumerable<Vector2Int> PreviewTargets(BattleContext context)
        {
            var origin=context.GetEffectivePlayerPosition();var tiles=new HashSet<Vector2Int>();
            if(productBomb){for(int dx=-1;dx<=1;dx++)tiles.Add(new Vector2Int(origin.X+3*context.ForwardX+dx,origin.Y));}
            else if(baseTargetType==DamageTargetType.All){for(int x=0;x<BattleField.GRID_WIDTH;x++)for(int y=0;y<BattleField.GRID_HEIGHT;y++)tiles.Add(new Vector2Int(x,y));}
            else foreach(var tile in GetBaseHitPanels(context,GetBaseTargets(context,baseTargetType)))tiles.Add(tile);
            foreach(var effect in context.UsedCard.Modifier.AdditionalEffects){
                if(effect.Trigger!=DerivativeTrigger.Immediate)continue;
                if(effect.EffectType==AdditionalEffectType.DelayedProjectile){tiles.Clear();tiles.Add(new Vector2Int(origin.X+effect.TargetOffset.X*context.ForwardX,origin.Y+effect.TargetOffset.Y));}
                if(effect.EffectType==AdditionalEffectType.Penetration||effect.EffectType==AdditionalEffectType.LaunchObstacleOnLine){tiles.Clear();for(int x=origin.X+context.ForwardX;x>=0&&x<BattleField.GRID_WIDTH;x+=context.ForwardX)tiles.Add(new Vector2Int(x,origin.Y));}
                if(effect.EffectType==AdditionalEffectType.Spread){foreach(var tile in tiles.ToArray()){tiles.Add(new Vector2Int(tile.X-1,tile.Y));tiles.Add(new Vector2Int(tile.X+1,tile.Y));}}
            }
            return tiles;
        }

        private void ExecuteCardEffect(BattleContext context)
        {
            context.ResolveAttackPreview();
            using (var influence = new AttackInfluence()) ExecuteHitbox(context.WithInfluence(influence));
        }

        private void ExecuteHitbox(BattleContext context, List<CardTarget> explicitTargets=null)
        {
            var card = context.UsedCard;
            if (productBomb) { RegisterProductBomb(context); return; }
            if(explicitTargets==null&&TrialInitialCardDefinitions.IsShot(trialInitialId)){RegisterInitialShot(context);return;}

            foreach (var effect in card.Modifier.AdditionalEffects) effect?.ValidateHitInvincibilityStages();
            var modifier = card.Modifier;
            var launch = modifier.AdditionalEffects.Find(e => e.EffectType == AdditionalEffectType.LaunchObstacleOnLine);
            if (launch != null) { ExecuteObstacleLaunchLine(context, launch); return; }

            // 最終的な威力を計算
            int finalDamage = card.GetFinalPower();
            ElementType finalElement = card.GetFinalElement();

            // 基本的な対象を取得
            var targets = explicitTargets??GetBaseTargets(context, baseTargetType);

            // 効果をトリガータイミングで分類
            var immediateEffects = new List<AdditionalEffect>();
            var onHitEffects = new List<AdditionalEffect>();
            var onDamageEffects = new List<AdditionalEffect>();
            var afterActionIfHitEffects = new List<AdditionalEffect>();
            var afterActionIfDamagedEffects = new List<AdditionalEffect>();

            foreach (var effect in modifier.AdditionalEffects)
            {
                switch (effect.Trigger)
                {
                    case DerivativeTrigger.Immediate:
                        immediateEffects.Add(effect);
                        break;
                    case DerivativeTrigger.OnHit:
                        onHitEffects.Add(effect);
                        break;
                    case DerivativeTrigger.OnDamage:
                        onDamageEffects.Add(effect);
                        break;
                    case DerivativeTrigger.AfterActionIfHit:
                        afterActionIfHitEffects.Add(effect);
                        break;
                    case DerivativeTrigger.AfterActionIfDamaged:
                        afterActionIfDamagedEffects.Add(effect);
                        break;
                }
            }

            // Immediate効果の中にダメージ処理を含むものがあるかチェック
            bool damageHandledByImmediate = immediateEffects.Exists(e =>
                e.EffectType == AdditionalEffectType.MultiHit ||
                e.EffectType == AdditionalEffectType.Penetration ||
                e.EffectType == AdditionalEffectType.Spread ||
                e.EffectType == AdditionalEffectType.DelayedProjectile); // 遅延投擲は着弾時にダメージ処理

            var immediateReceipts = context.GetAliveOpponents().ToDictionary(e => e,
                e => (hits: e.TotalHitsTaken, damage: e.TotalDamageTaken));

            // 1. Immediate効果を先に実行（パネル変化など）
            foreach (var effect in immediateEffects)
            {
                ApplyAdditionalEffect(context, effect, ref targets, finalDamage, finalElement);
            }

            // 2. ダメージ処理
            List<CardTarget> hitTargets = new List<CardTarget>();
            List<CardTarget> damagedTargets = new List<CardTarget>();

            bool needsHitTracking = onHitEffects.Count > 0 || onDamageEffects.Count > 0
                || afterActionIfHitEffects.Count > 0 || afterActionIfDamagedEffects.Count > 0;

            // Immediate効果でダメージ処理が完了している場合は、通常のダメージ処理をスキップ
            if (!damageHandledByImmediate)
            {
                // 移動・死亡通知で対象位置が変わる前に、今回当たる草むらを確定する。
                var burningPanels = card.Category == CardCategory.Attack && finalElement == ElementType.Fire
                    ? GetBaseHitPanels(context, targets).Where(p => context.Field.GetPanelType(p) == PanelType.Grass).ToArray()
                    : new Vector2Int[0];
                if (needsHitTracking)
                {
                    // ヒット判定とダメージを個別に記録
                    foreach (var target in targets)
                    {
                        if (target.IsDead) continue;

                        long hitsBefore = target.TotalHitsTaken;
                        long damageBefore = target.TotalDamageTaken;
                        target.TakeDamage(finalDamage, finalElement, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs,hitStopFrames,context.Influence);
                        if (target.TotalHitsTaken > hitsBefore) hitTargets.Add(target);

                        // 実際にダメージが入った場合
                        if (target.TotalDamageTaken > damageBefore)
                        {
                            damagedTargets.Add(target);
                        }
                    }
                }
                else
                {
                    // 派生効果がない場合は通常のダメージ処理
                    DealDamageToTargets(targets, finalDamage, finalElement, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
                }
                // 同一マスの全員へ地形補正を判定した後に燃やす。耐性100%でも消費する。
                foreach (var panel in burningPanels)
                    if (context.Field.GetPanelType(panel) == PanelType.Grass)
                        context.Field.ChangePanelType(panel, PanelType.Normal);
            }
            else if (needsHitTracking)
            {
                // HP反映を待たず、今回の同期効果で受理された命中とダメージを判定する。
                foreach (var pair in immediateReceipts)
                {
                    if (pair.Key.TotalHitsTaken > pair.Value.hits) hitTargets.Add(pair.Key);
                    if (pair.Key.TotalDamageTaken > pair.Value.damage) damagedTargets.Add(pair.Key);
                }
            }

            // 3. OnHit効果を実行（ヒットした敵に対して）
            if (hitTargets.Count > 0)
            {
                foreach (var effect in onHitEffects)
                {
                    ApplyDerivativeEffect(context, effect, hitTargets, finalDamage, finalElement);
                }
            }

            // 4. OnDamage効果を実行（ダメージを与えた敵に対して）
            if (damagedTargets.Count > 0)
            {
                foreach (var effect in onDamageEffects)
                {
                    ApplyDerivativeEffect(context, effect, damagedTargets, finalDamage, finalElement);
                }
            }

            // 5. 行動終了時：ヒット条件を満たしていれば発動
            if (afterActionIfHitEffects.Count > 0 && hitTargets.Count > 0)
            {
                foreach (var effect in afterActionIfHitEffects)
                {
                    ApplyDerivativeEffect(context, effect, hitTargets, finalDamage, finalElement);
                }
            }

            // 6. 行動終了時：ダメージ条件を満たしていれば発動
            if (afterActionIfDamagedEffects.Count > 0 && damagedTargets.Count > 0)
            {
                foreach (var effect in afterActionIfDamagedEffects)
                {
                    ApplyDerivativeEffect(context, effect, damagedTargets, finalDamage, finalElement);
                }
            }
        }

        /// <summary>
        /// 基本的な対象リストを取得
        /// </summary>
        // v1: ダンジョンは1マス=1論理座標。8座標/秒・60frame、最初の生存対象一体で消える。
        private void ExecuteObstacleLaunchLine(BattleContext context, AdditionalEffect effect)
        {
            var field = context.Field;
            var origin = context.GetEffectivePlayerPosition();
            int forward = context.ForwardX;
            if (!field.IsInBounds(origin) || (forward != 1 && forward != -1)) return;
            var opponents = context.GetAliveOpponents();
            CardTarget? At(Vector2Int tile) => opponents.Where(t => t.LogicalPosition == tile)
                .Select(t => (CardTarget?)t).FirstOrDefault();
            var card = context.UsedCard;
            for (int x=origin.X+forward; x>=0 && x<BattleField.GRID_WIDTH; x+=forward)
            {
                var tile = new Vector2Int(x, origin.Y);
                var obstacle = field.GetObstacle(tile);
                if (obstacle != null)
                {
                    // A normal obstacle stops this configured line but is not launched or damaged.
                    if (obstacle.IsDestroyed || obstacle.ObstacleId != effect.ImpactObstacleId) return;
                    var last = tile;
                    CardTarget? impact = null;
                    for (int nextX=x+forward; nextX>=0 && nextX<BattleField.GRID_WIDTH; nextX+=forward)
                    {
                        var next = new Vector2Int(nextX, origin.Y);
                        if (!field.CanMoveTo(next)) break;
                        impact = At(next);
                        if (impact.HasValue || field.IsOccupied(next)) break;
                        last = next;
                    }
                    if (last != tile)
                    {
                        field.RemoveObstacle(tile);
                        field.PlaceObstacle(last, obstacle);
                    }
                    impact?.TakeDamage(effect.Power, ElementType.None, AttackProperty.None, 0,
                        context.Battle.DefaultHitInvincibilityMs, influence: context.Influence);
                    return; // A stone impact replaces the projectile's own damage.
                }
                var target = At(tile);
                if (target.HasValue)
                {
                    DealDamageToTargets(new List<CardTarget>{target.Value}, card.GetFinalPower(), card.GetFinalElement(),
                        card.Properties, card.PoiseDamage, card.HitInvincibilityMs, context.Influence);
                    return;
                }
            }
        }

        private void RegisterInitialShot(BattleContext context)
        {
            var origin=context.GetEffectivePlayerPosition();long previous=0;
            var flight=new DelayedEffect(1000,new Vector2Int(origin.X+context.ForwardX*8,origin.Y),false);
            flight.SourcePosition=origin;flight.TargetPosition=new Vector2Int(origin.X+context.ForwardX*8,origin.Y);
            flight.ProjectileVisualKey="trial-initial-straight-v1";flight.CancelOnHole=false;
            flight.OnAdvanced=e=>{
                long distance=System.Math.Min(60,e.ElapsedDisplayFrames)*8;
                var hit=context.GetAliveOpponents().Where(t=>t.GridPosition.Y==origin.Y)
                    .Select(t=>new{Target=t,Distance=(long)(t.GridPosition.X-origin.X)*context.ForwardX*60})
                    .Where(t=>t.Distance>0&&t.Distance>=previous&&t.Distance<=distance).OrderBy(t=>t.Distance).FirstOrDefault();
                previous=distance;
                if(hit==null)return;
                e.OnAdvanced=null;e.RemainingTimeMs=0;
                ExecuteHitbox(context,new List<CardTarget>{hit.Target});
            };
            context.Battle.DelayedEffects.RegisterDelayedEffect(flight);
        }
        private List<CardTarget> GetBaseTargets(BattleContext context, DamageTargetType targetType)
        {
            var aliveEnemies = context.GetAliveOpponents();
            var targets = new List<CardTarget>();

            if (explosionCenter.HasValue) {
                var center = explosionCenter.Value;
                return aliveEnemies.Where(e => e.GridPosition.Y == center.Y && System.Math.Abs(e.GridPosition.X - center.X) <= 1).ToList();
            }
            if (aliveEnemies.Count == 0) return targets;
            if(trialInitialId==TrialInitialCardDefinitions.Spear||trialInitialId==TrialInitialCardDefinitions.WideSword){
                var origin=context.GetEffectivePlayerPosition();double length=trialInitialId==TrialInitialCardDefinitions.Spear?1.5:1, width=trialInitialId==TrialInitialCardDefinitions.WideSword?1.5:1;
                // 対象マスの矩形と厳密に重なる範囲。境界が接するだけでは命中しない。
                return aliveEnemies.Where(t=>{double dx=(t.GridPosition.X-origin.X)*context.ForwardX;return dx>0&&dx-.5<.5+length&&System.Math.Abs(t.GridPosition.Y-origin.Y)<(width+1)/2;})
                    .OrderBy(t=>(t.GridPosition.X-origin.X)*context.ForwardX).ThenBy(t=>System.Math.Abs(t.GridPosition.Y-origin.Y)).Take(1).ToList();
            }


            switch (targetType)
            {
                case DamageTargetType.Single:
                    var nearest = context.GetNearestForwardOpponent();
                    if (nearest.HasValue) targets.Add(nearest.Value);
                    break;

                case DamageTargetType.All:
                    targets.AddRange(aliveEnemies);
                    break;

                case DamageTargetType.FrontTile:
                    targets.AddRange(GetEnemiesInTileRange(context, 1));
                    break;

                case DamageTargetType.FrontTwoTiles:
                    targets.AddRange(GetEnemiesInTileRange(context, 2));
                    break;

                case DamageTargetType.FrontThreeTiles:
                    targets.AddRange(GetEnemiesInTileRange(context, 3));
                    break;
            }

            return targets;
        }

        /// <summary>
        /// 基本攻撃の命中パネルを取得。前方マス攻撃は空マスも含める。
        /// </summary>
        private IEnumerable<Vector2Int> GetBaseHitPanels(BattleContext context, List<CardTarget> targets)
        {
            if (explosionCenter.HasValue) {
                var center = explosionCenter.Value;
                for (int x = center.X - 1; x <= center.X + 1; x++) {
                    var position = new Vector2Int(x, center.Y);
                    if (context.Field.IsInBounds(position)) yield return position;
                }
                yield break;
            }
            int range = baseTargetType == DamageTargetType.FrontTile ? 1 :
                baseTargetType == DamageTargetType.FrontTwoTiles ? 2 :
                baseTargetType == DamageTargetType.FrontThreeTiles ? 3 : 0;
            if (range > 0)
            {
                var origin = context.GetEffectivePlayerPosition();
                for (int offset = 1; offset <= range; offset++)
                {
                    var position = new Vector2Int(origin.X + offset * context.ForwardX, origin.Y);
                    if (context.Field.IsInBounds(position)) yield return position;
                }
            }
            else
                foreach (var position in targets.Select(t => t.GridPosition).Distinct())
                    if (context.Field.IsInBounds(position)) yield return position;
        }

        private List<CardTarget> GetEnemiesInTileRange(BattleContext context, int range)
        {
            var result = new List<CardTarget>();
            var playerPos = context.GetEffectivePlayerPosition();  // TemporaryPlayerPositionを考慮
            var aliveEnemies = context.GetAliveOpponents();

            for (int i = 1; i <= range; i++)
            {
                Vector2Int targetPos = new Vector2Int(playerPos.X + i * context.ForwardX, playerPos.Y);
                foreach (var enemy in aliveEnemies)
                {
                    if (enemy.GridPosition.Equals(targetPos))
                    {
                        result.Add(enemy);
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// 追加効果を適用
        /// </summary>
        private void ApplyAdditionalEffect(
            BattleContext context,
            AdditionalEffect effect,
            ref List<CardTarget> targets,
            int damage,
            ElementType element)
        {
            switch (effect.EffectType)
            {
                case AdditionalEffectType.ChainCard:
                    // 無条件派生は本体ダメージより前に、指定されたカードを発動する。
                    ExecuteChainEffect(context, effect, targets);
                    break;

                case AdditionalEffectType.Spread:
                    // スプレッド効果: 着弾地点から前後1マスに拡散
                    ApplySpreadEffect(context, targets, damage, element);
                    break;

                case AdditionalEffectType.Penetration:
                    // 貫通効果: プレイヤーより前方の敵全てを対象に
                    targets = GetPenetratingTargets(context);
                    ApplyPenetratingDamage(context, targets, damage, element);
                    break;

                case AdditionalEffectType.MultiHit:
                    // 多段ヒット効果
                    int hitCount = effect.HitCount > 0 ? effect.HitCount : 3;
                    DealMultiHitDamage(targets, damage, element, hitCount, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, effect.HitInvincibilityStages, context.Influence);
                    break;

                case AdditionalEffectType.PanelIce:
                    // パネル変化: Ice
                    ApplyPanelChange(context, targets, PanelType.Ice);
                    DealDamageToTargets(targets, damage, element, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
                    break;

                case AdditionalEffectType.PanelMagma:
                    // パネル変化: Magma
                    ApplyPanelChange(context, targets, PanelType.Magma);
                    DealDamageToTargets(targets, damage, element, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
                    break;

                case AdditionalEffectType.PanelGrass:
                    // パネル変化: Grass
                    ApplyPanelChange(context, targets, PanelType.Grass);
                    DealDamageToTargets(targets, damage, element, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
                    break;

                case AdditionalEffectType.PanelCracked:
                    // パネル変化: Cracked
                    ApplyPanelChange(context, targets, PanelType.Cracked);
                    DealDamageToTargets(targets, damage, element, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
                    break;

                case AdditionalEffectType.PanelHole:
                    // パネル変化: Hole
                    ApplyPanelChange(context, targets, PanelType.Hole);
                    DealDamageToTargets(targets, damage, element, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
                    break;

                // ========== 全パネル変化 ==========
                case AdditionalEffectType.PanelIceAll:
                    ApplyPanelChangeAll(context, PanelType.Ice);
                    DealDamageToTargets(targets, damage, element, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
                    break;

                case AdditionalEffectType.PanelMagmaAll:
                    ApplyPanelChangeAll(context, PanelType.Magma);
                    DealDamageToTargets(targets, damage, element, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
                    break;

                case AdditionalEffectType.PanelGrassAll:
                    ApplyPanelChangeAll(context, PanelType.Grass);
                    DealDamageToTargets(targets, damage, element, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
                    break;

                case AdditionalEffectType.PanelCrackedAll:
                    ApplyPanelChangeAll(context, PanelType.Cracked);
                    DealDamageToTargets(targets, damage, element, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
                    break;

                case AdditionalEffectType.PanelHoleAll:
                    ApplyPanelChangeAll(context, PanelType.Hole);
                    DealDamageToTargets(targets, damage, element, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
                    break;

                // ========== 遅延効果 ==========
                case AdditionalEffectType.DelayedProjectile:
                    // 遅延投擲効果: 即座に登録のみ（実行は DelayedEffectSystem が担当）
                    RegisterDelayedProjectile(context, effect);
                    // 投擲物自体のダメージは着弾時に処理されるため、ここではダメージなし
                    break;

                default:
                    DealDamageToTargets(targets, damage, element, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
                    break;
            }
        }

        /// <summary>
        /// スプレッド効果を適用
        /// </summary>
        private void ApplySpreadEffect(BattleContext context, List<CardTarget> baseTargets, int damage, ElementType element)
        {
            if (baseTargets.Count == 0) return;

            var affectedEnemies = new HashSet<CardTarget>();
            var hitPanels = new HashSet<Vector2Int>();
            var aliveEnemies = context.GetAliveOpponents();

            // 各ターゲットの着弾地点から前後1マスに拡散
            foreach (var target in baseTargets)
            {
                Vector2Int center = target.GridPosition;
                var spreadPositions = new[]
                {
                    center,
                    new Vector2Int(center.X + 1, center.Y),
                    new Vector2Int(center.X - 1, center.Y)
                };

                foreach (var pos in spreadPositions)
                {
                    if (context.Field.IsInBounds(pos)) hitPanels.Add(pos);
                    foreach (var enemy in aliveEnemies)
                    {
                        if (enemy.GridPosition.Equals(pos))
                        {
                            affectedEnemies.Add(enemy);
                        }
                    }
                }
            }

            var burningPanels = element == ElementType.Fire
                ? hitPanels.Where(p => context.Field.GetPanelType(p) == PanelType.Grass).ToArray()
                : new Vector2Int[0];
            DealDamageToTargets(new List<CardTarget>(affectedEnemies), damage, element, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
            // 拡散の全対象へ補正を判定した後、敵がいない命中マスも含めて燃やす。
            foreach (var panel in burningPanels)
                if (context.Field.GetPanelType(panel) == PanelType.Grass)
                    context.Field.ChangePanelType(panel, PanelType.Normal);
        }

        private void ApplyPenetratingDamage(BattleContext context, List<CardTarget> targets, int damage, ElementType element)
        {
            var burningPanels = new List<Vector2Int>();
            var origin = context.GetEffectivePlayerPosition();
            if (element == ElementType.Fire)
            {
                for (int x = origin.X + context.ForwardX; x >= 0 && x < BattleField.GRID_WIDTH; x+=context.ForwardX)
                {
                    var panel = new Vector2Int(x, origin.Y);
                    if (context.Field.IsInBounds(panel) && context.Field.GetPanelType(panel) == PanelType.Grass)
                        burningPanels.Add(panel);
                }
            }
            DealDamageToTargets(targets, damage, element, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
            // 通過する全対象に地形補正を判定した後、空マスも含めて燃焼する。
            foreach (var panel in burningPanels)
                if (context.Field.GetPanelType(panel) == PanelType.Grass)
                    context.Field.ChangePanelType(panel, PanelType.Normal);
        }

        /// <summary>
        /// 貫通する敵リストを取得
        /// </summary>
        private List<CardTarget> GetPenetratingTargets(BattleContext context)
        {
            var result = new List<CardTarget>();
            var playerPos = context.GetEffectivePlayerPosition();
            var aliveEnemies = context.GetAliveOpponents();

            foreach (var enemy in aliveEnemies)
            {
                if ((enemy.GridPosition.X - playerPos.X)*context.ForwardX > 0 && enemy.GridPosition.Y == playerPos.Y)
                {
                    result.Add(enemy);
                }
            }

            return result;
        }

        /// <summary>
        /// 対象リストにダメージを与える
        /// </summary>
        private void DealDamageToTargets(List<CardTarget> targets, int damage, ElementType element, AttackProperty properties, int? poiseDamage, int hitInvincibilityMs, AttackInfluence influence)
        {
            foreach (var target in targets)
            {
                if (!target.IsDead)
                {
                    target.TakeDamage(damage, element, properties, poiseDamage, hitInvincibilityMs,hitStopFrames,influence);
                }
            }
        }

        /// <summary>
        /// 多段ヒットダメージを与える
        /// </summary>
        private void DealMultiHitDamage(List<CardTarget> targets, int damagePerHit, ElementType element, int hitCount, AttackProperty properties, int? poiseDamage, int hitInvincibilityMs, bool[] hitInvincibilityStages, AttackInfluence influence)
        {
            foreach (var target in targets)
            {
                for (int i = 0; i < hitCount; i++)
                {
                    if (!target.IsDead)
                    {
                        int duration = hitInvincibilityStages == null || hitInvincibilityStages[i] ? hitInvincibilityMs : 0;
                        target.TakeDamage(damagePerHit, element, properties, poiseDamage, duration,hitStopFrames,influence);
                    }
                }
            }
        }

        /// <summary>
        /// パネル変化を適用（対象の位置のみ）
        /// </summary>
        private void ApplyPanelChange(BattleContext context, List<CardTarget> targets, PanelType panelType)
        {
            foreach (var target in targets)
            {
                context.Field.ChangePanelType(target.GridPosition, panelType);
            }
        }

        /// <summary>
        /// 画面全体のパネルを変化
        /// </summary>
        private void ApplyPanelChangeAll(BattleContext context, PanelType panelType)
        {
            // BattleFieldの全グリッドを変更
            for (int x = 0; x < Battle.BattleField.GRID_WIDTH; x++)
            {
                for (int y = 0; y < Battle.BattleField.GRID_HEIGHT; y++)
                {
                    context.Field.ChangePanelType(new Vector2Int(x, y), panelType);
                }
            }
        }

        /// <summary>
        /// 派生効果を適用（OnHit/OnDamage用）
        /// ダメージ処理は既に完了しているため、効果のみを適用
        /// </summary>
        private void ApplyDerivativeEffect(
            BattleContext context,
            AdditionalEffect effect,
            List<CardTarget> targets,
            int damage,
            ElementType element)
        {
#if UNITY_EDITOR || DEBUG
            System.Diagnostics.Debug.WriteLine($"[ApplyDerivativeEffect] Type={effect.EffectType}, targets.Count={targets.Count}");
#endif
            switch (effect.EffectType)
            {
                case AdditionalEffectType.ChainCard:
                    // チェイン効果: ヒットした敵に対して別カードを発動
#if UNITY_EDITOR || DEBUG
                    System.Diagnostics.Debug.WriteLine($"[ApplyDerivativeEffect] ChainCard効果実行");
#endif
                    ExecuteChainEffect(context, effect, targets);
                    break;

                case AdditionalEffectType.Spread:
                    // スプレッド効果: 着弾地点から前後1マスに拡散
                    ApplySpreadEffect(context, targets, damage, element);
                    break;

                case AdditionalEffectType.Paralyze:
                    // 麻痺: 行動不能状態を付与
                    foreach (var t in targets)
                    {
                        if (!t.IsDead)
                        {
                            int durationMs = effect.Duration > 0 ? (int)(effect.Duration * 1000) : 3000;
                            t.ApplyStatus(new Domain.StatusEffect(Domain.StatusEffectType.Paralyze, durationMs));
                        }
                    }
                    break;

                case AdditionalEffectType.Poison:
                    // 毒: 継続ダメージを付与
                    foreach (var t in targets)
                    {
                        if (!t.IsDead)
                        {
                            int durationMs = effect.Duration > 0 ? (int)(effect.Duration * 1000) : 5000;
                            int damagePerTick = effect.PoisonIntervalFrames.HasValue ? effect.Power : effect.Power > 0 ? effect.Power : 5;
                            t.ApplyStatus(new Domain.StatusEffect(Domain.StatusEffectType.Poison, durationMs, damagePerTick,
                                poisonKind: effect.PoisonKind, poisonIntervalFrames: effect.PoisonIntervalFrames));
                        }
                    }
                    break;

                case AdditionalEffectType.Confusion:
                    // 混乱: 操作反転状態を付与
                    foreach (var t in targets)
                    {
                        if (!t.IsDead)
                        {
                            int durationMs = effect.Duration > 0 ? (int)(effect.Duration * 1000) : 3000;
                            t.ApplyStatus(new Domain.StatusEffect(Domain.StatusEffectType.Confusion, durationMs));
                        }
                    }
                    break;

                case AdditionalEffectType.Blind:
                    // 盲目: 相手の位置を視認できない状態を付与
                    foreach (var t in targets)
                    {
                        if (!t.IsDead)
                        {
                            int durationMs = effect.Duration > 0 ? (int)(effect.Duration * 1000) : 3000;
                            t.ApplyStatus(new Domain.StatusEffect(Domain.StatusEffectType.Blind, durationMs));
                        }
                    }
                    break;

                case AdditionalEffectType.PanelIce:
                    ApplyPanelChange(context, targets, PanelType.Ice);
                    break;

                case AdditionalEffectType.PanelMagma:
                    ApplyPanelChange(context, targets, PanelType.Magma);
                    break;

                case AdditionalEffectType.PanelGrass:
                    ApplyPanelChange(context, targets, PanelType.Grass);
                    break;

                case AdditionalEffectType.PanelCracked:
                    ApplyPanelChange(context, targets, PanelType.Cracked);
                    break;

                case AdditionalEffectType.PanelHole:
                    ApplyPanelChange(context, targets, PanelType.Hole);
                    break;

                // ========== 全パネル変化 ==========
                case AdditionalEffectType.PanelIceAll:
                    ApplyPanelChangeAll(context, PanelType.Ice);
                    break;

                case AdditionalEffectType.PanelMagmaAll:
                    ApplyPanelChangeAll(context, PanelType.Magma);
                    break;

                case AdditionalEffectType.PanelGrassAll:
                    ApplyPanelChangeAll(context, PanelType.Grass);
                    break;

                case AdditionalEffectType.PanelCrackedAll:
                    ApplyPanelChangeAll(context, PanelType.Cracked);
                    break;

                case AdditionalEffectType.PanelHoleAll:
                    ApplyPanelChangeAll(context, PanelType.Hole);
                    break;
            }
        }

        /// <summary>
        /// チェイン効果を実行（別のカードを連鎖発動）
        /// </summary>
        private void ExecuteChainEffect(BattleContext context, AdditionalEffect effect, List<CardTarget> hitTargets)
        {
#if UNITY_EDITOR || DEBUG
            System.Diagnostics.Debug.WriteLine($"[ExecuteChainEffect] 開始 hitTargets={hitTargets.Count}, ChainId={effect.ChainCardId}, Origin={effect.EffectOrigin}");
#endif
            // チェイン発動するカードIDを取得
            string chainCardId = effect.ChainCardId;
            bool isSelfChain = string.IsNullOrEmpty(chainCardId);

            Domain.Card chainCard;

            if (isSelfChain)
            {
                // 段階などの定義を保持し、Modifier除去と基本威力倍率の既存動作を維持する。
                chainCard = context.UsedCard.CreateSelfChainCopy(effect.Power);
            }
            else
            {
                // 別カードを発動
#if UNITY_EDITOR || DEBUG
                System.Diagnostics.Debug.WriteLine($"[ExecuteChainEffect] GetCardById('{chainCardId}')");
#endif
                chainCard = context.GetCardById(chainCardId);
                if (chainCard == null)
                {
#if UNITY_EDITOR || DEBUG
                    System.Diagnostics.Debug.WriteLine($"[ExecuteChainEffect] カード未発見: {chainCardId}");
#endif
                    // カードが見つからない場合はスキップ
                    return;
                }
#if UNITY_EDITOR || DEBUG
                System.Diagnostics.Debug.WriteLine($"[ExecuteChainEffect] カード取得成功: {chainCard.Name}");
#endif
            }

            // 発動位置を決定
            bool useHitPosition = effect.EffectOrigin == ChainEffectOrigin.HitPosition;
#if UNITY_EDITOR || DEBUG
            System.Diagnostics.Debug.WriteLine($"[ExecuteChainEffect] useHitPosition={useHitPosition}");
#endif

            if (useHitPosition)
            {
                // ヒット位置から発動: ヒットした各敵の位置を基準に発動
#if UNITY_EDITOR || DEBUG
                System.Diagnostics.Debug.WriteLine($"[ExecuteChainEffect] ヒット位置モード開始");
#endif
                foreach (var target in hitTargets)
                {
                    if (target.IsDead)
                    {
#if UNITY_EDITOR || DEBUG
                        System.Diagnostics.Debug.WriteLine($"[ExecuteChainEffect] {target.Name}は死亡済みスキップ");
#endif
                        continue;
                    }

#if UNITY_EDITOR || DEBUG
                    System.Diagnostics.Debug.WriteLine($"[ExecuteChainEffect] {target.Name}位置{target.GridPosition}からチェイン");
#endif
                    // チェインカード用の新しいBattleContextを作成
                    var chainContext = context.ForCard(chainCard);
                    chainContext.InheritDerivatives(context);

                    // ヒットした敵の位置を一時的なプレイヤー位置として設定
                    chainContext.TemporaryPlayerPosition = target.GridPosition;

                    // チェインカードのデータベースアクセスも引き継ぐ
                    chainContext.CardDatabase = context.CardDatabase;

                    // チェインカードの効果を実行
                    var chainEffect = CardEffectFactory.CreateEffect(chainCard);
#if UNITY_EDITOR || DEBUG
                    System.Diagnostics.Debug.WriteLine($"[ExecuteChainEffect] チェイン効果Execute開始");
#endif
                    chainEffect.Execute(chainContext);
#if UNITY_EDITOR || DEBUG
                    System.Diagnostics.Debug.WriteLine($"[ExecuteChainEffect] チェイン効果Execute完了");
#endif
                }
            }
            else
            {
                // プレイヤー位置から発動: 元の位置を基準に発動
                // 自分自身を再発動する場合はhitTargetsの数だけ実行しない（1回だけ実行）
                var chainContext = context.ForCard(chainCard);
                chainContext.InheritDerivatives(context);

                // 多段の派生でも、実プレイヤーではなく直前のカードの発動位置を継承する。
                chainContext.TemporaryPlayerPosition = context.GetEffectivePlayerPosition();

                // チェインカードのデータベースアクセスも引き継ぐ
                chainContext.CardDatabase = context.CardDatabase;

                // チェインカードの効果を実行
                var chainEffect = CardEffectFactory.CreateEffect(chainCard);
                chainEffect.Execute(chainContext);
            }
        }

        /// <summary>
        /// 遅延投擲効果を登録
        /// </summary>
        private void RegisterDelayedProjectile(BattleContext context, AdditionalEffect effect)
        {
            // 着弾位置を計算（プレイヤー位置 + 相対オフセット）
            Vector2Int playerPos = context.GetEffectivePlayerPosition();
            Vector2Int targetPosition = new Vector2Int(
                playerPos.X + effect.TargetOffset.X * context.ForwardX,
                playerPos.Y + effect.TargetOffset.Y
            );

#if UNITY_EDITOR || DEBUG
            System.Diagnostics.Debug.WriteLine($"[RegisterDelayedProjectile] 投擲登録: 着弾位置={targetPosition}, 遅延={effect.DelayTime}秒");
#endif

            var delayedEffect = new Battle.DelayedEffect((int)(effect.DelayTime * 1000f), targetPosition, effect.CancelOnHole)
            {
                SourcePosition = playerPos,
                ProjectileVisualKey = context.ProjectileVisualKey,
                ExecuteAction = () =>
                {
                    // 着弾時の処理
                    using (var influence = new AttackInfluence())
                        ExecuteProjectileLanding(context.WithInfluence(influence), effect, targetPosition);
                },
                OnCancelled = () =>
                {
                    // キャンセル時のログ（デバッグ用）
#if UNITY_EDITOR || DEBUG
                    System.Diagnostics.Debug.WriteLine($"[RegisterDelayedProjectile] 穴パネルに落下してキャンセル: {targetPosition}");
#endif
                }
            };

            context.Battle.DelayedEffects.RegisterDelayedEffect(delayedEffect);
        }

        /// <summary>
        /// 投擲物着弾時の処理
        /// </summary>
        private void ExecuteProjectileLanding(BattleContext context, AdditionalEffect effect, Vector2Int landingPosition)
        {
#if UNITY_EDITOR || DEBUG
            System.Diagnostics.Debug.WriteLine($"[ExecuteProjectileLanding] 着弾: {landingPosition}, Power={context.UsedCard.Power}");
#endif

            // 着弾地点の敵を取得
            var landingTargets = context.GetAliveOpponents()
                .Where(e => !e.IsDead && e.GridPosition == landingPosition)
                .ToList();

            // 直接ダメージ（Power > 0 の場合）
            if (context.UsedCard.Power > 0)
            {
#if UNITY_EDITOR || DEBUG
                System.Diagnostics.Debug.WriteLine($"[ExecuteProjectileLanding] 直接ダメージ: {context.UsedCard.Power}, ターゲット数={landingTargets.Count}");
#endif
                var element = context.UsedCard.GetFinalElement();
                bool burnsGrass = element == ElementType.Fire && context.Field.IsInBounds(landingPosition)
                    && context.Field.GetPanelType(landingPosition) == PanelType.Grass;
                DealDamageToTargets(landingTargets, context.UsedCard.Power, element, context.UsedCard.Properties, context.UsedCard.PoiseDamage, context.UsedCard.HitInvincibilityMs, context.Influence);
                // 着弾時の全対象を判定してから燃焼。直接攻撃は空の着弾マスにも当たる。
                if (burnsGrass && context.Field.GetPanelType(landingPosition) == PanelType.Grass)
                    context.Field.ChangePanelType(landingPosition, PanelType.Normal);
            }

            // チェイン効果を発動（爆風など）
            if (!string.IsNullOrEmpty(effect.ChainCardId))
            {
#if UNITY_EDITOR || DEBUG
                System.Diagnostics.Debug.WriteLine($"[ExecuteProjectileLanding] チェイン効果実行: {effect.ChainCardId}");
#endif
                ExecuteChainEffectAtPosition(context, effect, landingPosition);
            }
        }

        /// <summary>
        /// 指定位置からチェイン効果を実行
        /// </summary>
        private void ExecuteChainEffectAtPosition(BattleContext context, AdditionalEffect effect, Vector2Int position)
        {
            var chainCard = context.GetCardById(effect.ChainCardId);
            if (chainCard == null)
            {
#if UNITY_EDITOR || DEBUG
                System.Diagnostics.Debug.WriteLine($"[ExecuteChainEffectAtPosition] カード未発見: {effect.ChainCardId}");
#endif
                return;
            }

            var chainContext = context.ForCard(chainCard);
            chainContext.TemporaryPlayerPosition = position; // 着弾位置から発動
            chainContext.CardDatabase = context.CardDatabase;

            var chainEffect = CardEffectFactory.CreateEffect(chainCard);
            chainEffect.Execute(chainContext);
        }
    }
}
