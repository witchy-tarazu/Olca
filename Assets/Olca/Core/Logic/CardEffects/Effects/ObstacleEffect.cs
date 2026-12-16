using System;
using System.Collections.Generic;
using Olca.Core.Logic.Battle;
using Olca.Core.Domain;

namespace Olca.Core.Logic.CardEffects.Effects
{
    /// <summary>
    /// 指定位置に障害物（ロックキューブ等）を設置するカード効果
    /// </summary>
    public class ObstacleEffect : ICardEffect
    {
        private readonly Vector2Int offset;
        private readonly int obstacleHp;
        private readonly string obstacleId;
        private readonly SensorWindow sensor;
        private readonly Action<BattleContext, Enemy> onEntry;

        /// <summary>設置時の向きに沿う一列を、一度だけ開く攻撃窓で監視する。</summary>
        public sealed class SensorWindow
        {
            public int ArmingFrames { get; }
            public int PlacementFrames { get; }
            public int AttackFrames { get; }
            public int Range { get; }

            public SensorWindow(int armingFrames, int placementFrames, int attackFrames, int range)
            {
                if (armingFrames < 0 || armingFrames >= placementFrames) throw new ArgumentOutOfRangeException(nameof(armingFrames));
                if (attackFrames <= 0) throw new ArgumentOutOfRangeException(nameof(attackFrames));
                if (range <= 0) throw new ArgumentOutOfRangeException(nameof(range));
                ArmingFrames = armingFrames;
                PlacementFrames = placementFrames;
                AttackFrames = attackFrames;
                Range = range;
            }
        }

        public ObstacleEffect(Vector2Int offset, int obstacleHp, string obstacleId,
            SensorWindow sensor, Action<BattleContext, Enemy> onEntry) : this(offset, obstacleHp, obstacleId)
        {
            this.sensor = sensor ?? throw new ArgumentNullException(nameof(sensor));
            this.onEntry = onEntry ?? throw new ArgumentNullException(nameof(onEntry));
        }

        /// <param name="offset">プレイヤー位置からの相対座標（例: 前方1マスは (1,0)）</param>
        /// <param name="obstacleHp">障害物の耐久値</param>
        /// <param name="obstacleId">障害物ID</param>
        public ObstacleEffect(Vector2Int offset, int obstacleHp, string obstacleId = "rock_cube")
        {
            if (obstacleHp <= 0) throw new ArgumentException("耐久値は1以上である必要があります", nameof(obstacleHp));
            if (string.IsNullOrEmpty(obstacleId)) throw new ArgumentException("障害物IDが無効です", nameof(obstacleId));
            this.offset = offset;
            this.obstacleHp = obstacleHp;
            this.obstacleId = obstacleId;
        }

        public void Execute(BattleContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            if (sensor != null && (context.EnemySource != null || context.Battle.IsGameOver)) return;

            var playerPos = context.GetEffectivePlayerPosition();
            var targetPos = new Vector2Int(playerPos.X + offset.X, playerPos.Y + offset.Y);

            // 設置不可の場合はスキップ
            if (!context.Field.CanPlaceObstacle(targetPos)) return;

            var obstacle = new Battle.FieldObstacle(obstacleId, obstacleHp);
            context.Field.PlaceObstacle(targetPos, obstacle);
            if (sensor != null) Observe(context, targetPos, obstacle);
        }

        private void Observe(BattleContext context, Vector2Int origin, FieldObstacle obstacle)
        {
            var field = context.Field;
            var battle = context.Battle;
            int direction = context.ForwardX;
            var timer = DelayedEffect.InFrames(DelayedEffectType.Startup, sensor.PlacementFrames);
            var previous = new Dictionary<Enemy, int>();
            var current = new Dictionary<Enemy, int>();
            long observedFrame = -1;
            long attackStart = -1;
            bool initialized = false;
            bool OwnsPosition() => ReferenceEquals(field.GetObstacle(origin), obstacle);

            timer.OnFinished = () => { if (OwnsPosition()) field.RemoveObstacle(origin); };
            timer.OnAdvanced = clock =>
            {
                if (!OwnsPosition() || obstacle.IsDestroyed) { clock.RemainingTimeMs = 0; return; }
                long frame = clock.ElapsedDisplayFrames;
                if (frame == observedFrame || frame < sensor.ArmingFrames || clock.RemainingTimeMs <= 0 ||
                    (attackStart >= 0 && frame - attackStart >= sensor.AttackFrames)) return;
                observedFrame = frame;
                current.Clear();
                foreach (var enemy in context.Enemies)
                {
                    var cell = enemy.GetLogicalPosition();
                    int distance = (cell.X - origin.X) * direction;
                    if (!enemy.IsDead && cell.Y == origin.Y && distance > 0 && distance <= sensor.Range)
                        current[enemy] = cell.X;
                }

                // 発射前は射線への進入だけを検出し、発射中は同一行の確定セル移動も拾う。
                bool firing = attackStart >= 0;
                if (initialized)
                    foreach (var enemy in context.Enemies)
                    {
                        if (enemy.IsDead || !current.TryGetValue(enemy, out int x)) continue;
                        if (previous.TryGetValue(enemy, out int lastX) && (!firing || lastX == x)) continue;
                        if (attackStart < 0) attackStart = frame;
                        onEntry(context, enemy);
                        if (battle.IsGameOver || !OwnsPosition() || obstacle.IsDestroyed) return;
                    }
                initialized = true;
                (previous, current) = (current, previous);
            };
            battle.DelayedEffects.RegisterDelayedEffect(timer);
        }
    }
}
