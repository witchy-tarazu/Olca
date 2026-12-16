using NUnit.Framework;
using Olca.Core.Domain;
using Olca.Core.Logic.Battle;
using Olca.Core.Logic.CardEffects;
using Olca.Core.Logic.CardEffects.Effects;
using Olca.Tests.Mocks;
using System.Collections.Generic;

namespace Olca.Tests.CardEffects
{
    /// <summary>
    /// 障害物設置効果のテスト
    /// </summary>
    [TestFixture]
    public class ObstacleEffectTests
    {
        private BattleSystem battle;
        private PlayerCharacter player;
        private BattleField field;
        private Deck deck;

        [SetUp]
        public void SetUp()
        {
            player = new PlayerCharacter(100, new Vector2Int(2, 0));
            var enemies = new List<Enemy>
            {
                new Enemy("slime", "スライム", 50, ElementType.None, new Vector2Int(4, 0))
            };
            var cards = new List<Card>
            {
                new Card("rock_cube", "ロックキューブ", 1, CardRarity.Normal, CardCategory.Field, ElementType.None, CardSeries.Canon, 0, "障害物設置"),
            };
            deck = new Deck(cards);
            battle = new BattleSystem(player, enemies, deck, logger: new MockLogger());
            field = battle.Field;
        }

        private List<Enemy> StartSensor(params Enemy[] targets)
        {
            player.MoveTo(new Vector2Int(1, 0));
            battle = new BattleSystem(player, new List<Enemy>(targets), deck, logger: new MockLogger());
            var hits = new List<Enemy>();
            var effect = new ObstacleEffect(new Vector2Int(1, 0), 50, "sensor",
                new ObstacleEffect.SensorWindow(1, 180, 44, 2), (_, target) => hits.Add(target));
            effect.Execute(new BattleContext(battle, null));
            battle.DelayedEffects.Update(17);
            return hits;
        }

        private void Step(Enemy target, int x)
        {
            target.MoveTo(new Vector2Int(x, 0));
            battle.DelayedEffects.Update(17);
        }

        [Test]
        public void 感知窓_静止と一時移動では再命中しない()
        {
            var target = battle.Enemies[0];
            target.MoveTo(new Vector2Int(5, 0));
            var hits = StartSensor(target);
            Step(target, 4);
            Step(target, 4);
            target.MoveTemporarily(new Vector2Int(3, 0));
            battle.DelayedEffects.Update(17);
            target.ReturnToOriginalPosition();
            battle.DelayedEffects.Update(17);
            CollectionAssert.AreEqual(new[] { target }, hits);
        }

        [Test]
        public void 感知窓_発射中の確定移動と元セルへの復路で再命中する()
        {
            var target = battle.Enemies[0];
            target.MoveTo(new Vector2Int(5, 0));
            var hits = StartSensor(target);
            Step(target, 4);
            Step(target, 3);
            Step(target, 4);
            CollectionAssert.AreEqual(new[] { target, target, target }, hits);
        }

        [Test]
        public void 感知窓_退場後の再進入を検出する()
        {
            var target = battle.Enemies[0];
            target.MoveTo(new Vector2Int(5, 0));
            var hits = StartSensor(target);
            Step(target, 4);
            Step(target, 5);
            Assert.AreEqual(1, hits.Count);
            Step(target, 4);
            Assert.AreEqual(2, hits.Count);
        }

        [Test]
        public void 感知窓_別の敵が同じセルへ入っても独立に命中する()
        {
            var first = battle.Enemies[0];
            first.MoveTo(new Vector2Int(5, 0));
            var second = new Enemy("other", "敵", 50, ElementType.None, new Vector2Int(0, 0));
            var hits = StartSensor(first, second);
            Step(first, 4);
            first.MoveTo(new Vector2Int(5, 0));
            Step(second, 4);
            CollectionAssert.AreEqual(new[] { first, second }, hits);
        }

        [Test]
        public void 感知窓_破壊後の移動には命中しない()
        {
            var target = battle.Enemies[0];
            target.MoveTo(new Vector2Int(5, 0));
            var hits = StartSensor(target);
            Step(target, 4);
            battle.Field.GetObstacle(new Vector2Int(2, 0)).TakeDamage(50);
            Step(target, 3);
            Assert.AreEqual(1, hits.Count);
            Assert.IsNull(battle.Field.GetObstacle(new Vector2Int(2, 0)));
        }

        [Test]
        public void 感知窓_発射前と終了後は内側の移動で発射しない()
        {
            var target = battle.Enemies[0];
            var hits = StartSensor(target);
            Step(target, 3);
            Assert.IsEmpty(hits);
            Step(target, 5);
            Step(target, 4);
            battle.DelayedEffects.Update(750);
            Step(target, 3);
            Assert.AreEqual(1, hits.Count);
        }

        [Test]
        public void ObstacleEffectで指定位置に障害物が設置される()
        {
            // プレイヤー(X=2)の前方1マス(X=3)に設置
            var effect = new ObstacleEffect(new Vector2Int(1, 0), 50);
            var card = new Card("rock_cube", "ロックキューブ", 1, CardRarity.Normal, CardCategory.Field, ElementType.None, CardSeries.Canon, 0, "障害物");
            var context = new BattleContext(battle, card);

            effect.Execute(context);

            var obstacle = field.GetObstacle(new Vector2Int(3, 0));
            Assert.IsNotNull(obstacle, "障害物が設置されているはず");
            Assert.AreEqual(50, obstacle.Hp);
        }

        [Test]
        public void フィールド範囲外への設置は無視される()
        {
            // X=2から右に100マス（範囲外）
            var effect = new ObstacleEffect(new Vector2Int(100, 0), 50);
            var card = new Card("rock_cube", "ロックキューブ", 1, CardRarity.Normal, CardCategory.Field, ElementType.None, CardSeries.Canon, 0, "障害物");
            var context = new BattleContext(battle, card);

            Assert.DoesNotThrow(() => effect.Execute(context), "範囲外でも例外が出ないはず");
        }

        [Test]
        public void 既存障害物がある位置には設置できない()
        {
            var pos = new Vector2Int(3, 0);
            field.PlaceObstacle(pos, new FieldObstacle("rock", 50));

            var effect = new ObstacleEffect(new Vector2Int(1, 0), 30);
            var card = new Card("rock_cube", "ロックキューブ", 1, CardRarity.Normal, CardCategory.Field, ElementType.None, CardSeries.Canon, 0, "障害物");
            var context = new BattleContext(battle, card);

            effect.Execute(context);

            // 元の障害物(50HP)が残っているはず
            Assert.AreEqual(50, field.GetObstacle(pos).Hp, "元の障害物が上書きされないはず");
        }

        [Test]
        public void 障害物があるマスは移動不可になる()
        {
            var pos = new Vector2Int(3, 0);
            field.PlaceObstacle(pos, new FieldObstacle("rock", 50));

            Assert.IsFalse(field.CanMoveTo(pos), "障害物のあるマスは移動不可のはず");
        }

        [Test]
        public void FieldObstacleのHP0以下は例外をスローする()
        {
            Assert.Throws<System.ArgumentException>(() => new FieldObstacle("rock", 0));
        }

        [Test]
        public void FieldObstacleはTakeDamageでHPが減る()
        {
            var obstacle = new FieldObstacle("rock", 50);

            obstacle.TakeDamage(20);

            Assert.AreEqual(30, obstacle.Hp);
        }

        [Test]
        public void FieldObstacleはHP0になると破壊済みになる()
        {
            var obstacle = new FieldObstacle("rock", 20);

            obstacle.TakeDamage(20);

            Assert.IsTrue(obstacle.IsDestroyed);
        }
    }
}
