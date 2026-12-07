using System;
using System.Collections.Generic;
using System.Linq;
using Olca.Core.Domain;
using Olca.Core.Interfaces;

namespace Olca.Core.Logic.Battle
{
    /// <summary>
    /// カスタム画面システム
    /// カードの選択とデッキ操作を管理
    /// </summary>
    public class CustomScreenSystem
    {
        public CustomScreenCommands Commands { get; }
        private readonly Deck deck;
        private readonly List<Card> currentHand; // 現在表示されているカード
        private readonly List<Card> selectedCards; // カスタム画面で今回選択中のカード（確定前）
        private readonly List<Card> availableCards; // バトル中に使用可能なカード（確定済み）
        private readonly List<CustomizationHistory> customizationHistory = new List<CustomizationHistory>();

        private sealed class HandSlot
        {
            public Card Original;
            public Card MaterialSnapshot;
        }

        private sealed class CustomizationHistory
        {
            public Card Result;
            public List<HandSlot> HandBefore;
        }

        /// <summary>画面を閉じるまで保持する、成功した加工の履歴数</summary>
        public int CustomizationUndoCount => customizationHistory.Count;

        /// <summary>確定済み使用キューへ移していない最新の加工を取り消せるか</summary>
        public bool CanUndoCustomization => IsOpen && !IsConfirming && customizationHistory.Count > 0 &&
            (currentHand.Contains(customizationHistory[customizationHistory.Count - 1].Result) ||
             selectedCards.Contains(customizationHistory[customizationHistory.Count - 1].Result));

        private int maxHandSize;
        private IRandomProvider openingRandom;
        private readonly List<Card> previewDraws = new List<Card>();
        private readonly List<Card> previewCopies = new List<Card>();
        private sealed class HandConversion { public Card Original, Current; }
        private readonly List<HandConversion> previewConversions = new List<HandConversion>();
        private TransformationDefenseDefinition activeCardConversion;
        public event Action OnHandChanged;
        internal event Action OnOpening;

        internal void PreviewHandLimit(int limit, TransformationDefenseDefinition definition)
        {
            RollbackPreviewDraws();
            SetMaxHandSize(limit);
            int count = Math.Max(0, limit - currentHand.Count - selectedCards.Count);
            var drawn = deck.DrawCards(count, openingRandom);
            previewDraws.AddRange(drawn); previewCopies.AddRange(drawn); currentHand.AddRange(drawn);
            // 一段だけ置換し、変換先が別ルールに一致しても同じ選択内で再変換しない。
            for (int i = 0; i < currentHand.Count; i++) {
                var converted = definition.ConvertHandCard(currentHand[i]);
                if (converted == null) continue;
                previewConversions.Add(new HandConversion { Original = currentHand[i], Current = converted });
                currentHand[i] = converted;
            }
            OnHandChanged?.Invoke();
        }
        internal void CommitPreviewDraws(TransformationDefenseDefinition definition = null)
        {
            previewDraws.Clear(); previewCopies.Clear(); previewConversions.Clear();
            if (definition != null) activeCardConversion = definition;
        }
        internal void ClearActiveCardConversion() => activeCardConversion = null;
        internal void CancelPreviewHandLimit(int limit)
        {
            RollbackPreviewDraws(); SetMaxHandSize(limit); OnHandChanged?.Invoke();
        }
        private void RollbackPreviewDraws()
        {
            if (previewDraws.Count == 0 && previewConversions.Count == 0) return;
            // 追加分を素材とする加工だけを依存順に遡る。無関係な加工は残す。
            var dependent = new HashSet<Card>(previewCopies.Concat(previewConversions.Select(c => c.Current)));
            var undo = new HashSet<CustomizationHistory>();
            foreach (var history in customizationHistory)
                if (history.HandBefore.Any(slot => slot.MaterialSnapshot != null && dependent.Contains(slot.Original))) {
                    dependent.Add(history.Result); undo.Add(history);
                }
            for (int i = customizationHistory.Count - 1; i >= 0; i--)
                if (undo.Contains(customizationHistory[i])) UndoCustomizationAt(i);
            foreach (var conversion in previewConversions) {
                int index = currentHand.IndexOf(conversion.Current);
                if (index >= 0) currentHand[index] = conversion.Original;
                index = selectedCards.IndexOf(conversion.Current);
                if (index >= 0) selectedCards[index] = conversion.Original;
                foreach (var history in customizationHistory)
                    foreach (var slot in history.HandBefore)
                        if (ReferenceEquals(slot.Original, conversion.Current)) slot.Original = conversion.Original;
            }
            foreach (var card in previewCopies) { currentHand.Remove(card); selectedCards.Remove(card); }
            deck.ReturnPreviewDraws(previewDraws);
            CommitPreviewDraws();
        }

        private int maxSelectionCount; // 最大選択枚数
        private int maxCost; // 最大コスト

        // カスタマイズシステム（省略可能）
        private readonly ExceedSystem exceedSystem;
        private readonly TuningSystem tuningSystem;
        private readonly FusionSystem fusionSystem;

        /// <summary>現在の手札</summary>
        public IReadOnlyList<Card> CurrentHand => currentHand.AsReadOnly();

        /// <summary>次のカスタムで選択できる未使用カードが手札または山札にあるか。</summary>
        public bool HasCardsToSelect => currentHand.Count > 0 || !deck.IsEmpty;

        /// <summary>カスタム画面で選択中のカード</summary>
        public IReadOnlyList<Card> SelectedCards => selectedCards.AsReadOnly();

        /// <summary>バトル中に使用可能なカード（確定済みのカードのみ）</summary>
        public IReadOnlyList<Card> AvailableCards => availableCards.AsReadOnly();

        /// <summary>手札上限</summary>
        public int MaxHandSize => maxHandSize;

        /// <summary>最大選択枚数</summary>
        public int MaxSelectionCount => maxSelectionCount;

        /// <summary>最大コスト</summary>
        public int MaxCost => maxCost;

        /// <summary>残りコスト</summary>
        public int RemainingCost => maxCost - GetTotalUsedCost();

        /// <summary>カスタム画面が開いているか</summary>
        public bool IsOpen { get; private set; }

        /// <summary>確定後、close演出の完了待ちか</summary>
        public bool IsConfirming { get; private set; }

        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <param name="exceedSystem">超越システム（省略可能）</param>
        /// <param name="tuningSystem">調律システム（省略可能）</param>
        /// <param name="fusionSystem">融合システム（省略可能）</param>
        public CustomScreenSystem(Deck deck, int maxHandSize = 5, int maxSelectionCount = 5, int maxCost = 10,
            ExceedSystem exceedSystem = null, TuningSystem tuningSystem = null, FusionSystem fusionSystem = null)
        {
            this.deck = deck ?? throw new ArgumentNullException(nameof(deck));
            this.currentHand = new List<Card>();
            this.selectedCards = new List<Card>();
            this.availableCards = new List<Card>();
            this.maxHandSize = maxHandSize;
            this.maxSelectionCount = maxSelectionCount;
            this.maxCost = maxCost;
            this.exceedSystem = exceedSystem;
            this.tuningSystem = tuningSystem;
            this.fusionSystem = fusionSystem;
            Commands = new CustomScreenCommands(this);
        }

        /// <summary>
        /// カスタム画面を開く（バトルシステムから未使用カードを受け取る）
        /// </summary>
        /// <param name="remainingCards">バトル中に未使用だったカード</param>
        private bool checkpointFirstOpen;
        internal void RestoreCheckpointHand(IReadOnlyList<Card> cards)
        {
            if (IsOpen || currentHand.Count > 0) throw new InvalidOperationException("初回手札は開始前だけ復元できます");
            currentHand.AddRange(cards); checkpointFirstOpen = true;
        }

        public void Open(IEnumerable<Card> remainingCards, IRandomProvider random)
        {
            if (IsOpen) return;
            if (remainingCards == null) throw new ArgumentNullException(nameof(remainingCards));

            openingRandom = random ?? throw new ArgumentNullException(nameof(random));
            // 公開Openの直接呼出でも、補充前に変身期間・実効上限を確定する。
            OnOpening?.Invoke();
            customizationHistory.Clear();
            IsOpen = true;
            IsConfirming = false;

            // バトルシステムから受け取った未使用カードを保持
            availableCards.Clear();
            availableCards.AddRange(remainingCards);

            // 仕様: 選択しなかったカードは次のターンも手札に残る
            // 手札が上限になるまでドロー（既存の手札枚数を考慮）
            int drawCount = maxHandSize - currentHand.Count;
            if (drawCount > 0 && !checkpointFirstOpen)
            {
                var drawnCards = deck.DrawCards(drawCount, random);
                foreach (var card in drawnCards) currentHand.Add(activeCardConversion?.ConvertHandCard(card) ?? card);
            }

            checkpointFirstOpen = false;
            OnScreenOpened?.Invoke(currentHand);
        }

        /// <summary>
        /// カードを選択
        /// </summary>
        public bool TrySelectCard(Card card)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            if (IsConfirming || !currentHand.Contains(card)) return false;

            // 選択枚数制限チェック
            if (selectedCards.Count >= maxSelectionCount)
            {
                OnSelectionFailed?.Invoke($"最大{maxSelectionCount}枚まで選択できます");
                return false;
            }

            // コスト制限チェック
            int currentCost = GetTotalUsedCost();
            int cardCost = CalculateCardCost(card);
            if (currentCost + cardCost > maxCost)
            {
                OnSelectionFailed?.Invoke($"コストが上限（{maxCost}）を超えます");
                return false;
            }

            // 選択成功
            selectedCards.Add(card);
            currentHand.Remove(card);

            OnCardSelected?.Invoke(card);
            return true;
        }


        /// <summary>
        /// 使用順を保持するため、最後に選択したカードだけ解除する
        /// </summary>
        public bool TryDeselectCard(Card card)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            if (IsConfirming || selectedCards.Count == 0 || !ReferenceEquals(selectedCards[selectedCards.Count - 1], card))
                return false;

            selectedCards.RemoveAt(selectedCards.Count-1);
            currentHand.Add(card);OnCardDeselected?.Invoke(card);return true;
        }

        /// <summary>選択済みスロットから指定した個体一枚だけを戻す。残りの使用順は維持する。</summary>
        public bool TryRemoveSelectedCard(Card card)
        {
            if(card==null)throw new ArgumentNullException(nameof(card));
            if(!IsOpen||IsConfirming)return false;
            int index=selectedCards.FindIndex(value=>ReferenceEquals(value,card));
            if(index<0)return false;
            selectedCards.RemoveAt(index);currentHand.Add(card);
            OnCardDeselected?.Invoke(card);return true;
        }

        /// <summary>
        /// 確定ボタンが有効かどうか
        /// </summary>
        public bool CanConfirm()
        {
            // カスタム画面が開いていれば、0枚選択でも確定可能
            return IsOpen && !IsConfirming && GetTotalUsedCost() <= maxCost;
        }

        /// <summary>
        /// 選択を確定してカスタム画面を閉じる準備をする
        /// IsOpenはまだtrueのまま（アニメーション中はゲージを停止するため）
        /// </summary>
        public void Confirm()
        {
            if (!CanConfirm()) return;
            IsConfirming = true;

            // 仕様:
            // - 今回1枚以上選択した場合: availableCardsをクリアし、selectedCardsの内容をavailableCardsに移動
            // - 今回0枚選択した場合: availableCardsをそのまま保持
            // - 選択しなかったカード（currentHand）は次回も保持される
            if (selectedCards.Count > 0)
            {
                // 前回の使用可能カードを破棄し、今回選択したカードを使用可能にする
                availableCards.Clear();
                availableCards.AddRange(selectedCards);
                selectedCards.Clear();
            }
            // else: 何も選択していない場合は、前回の使用可能カードをそのまま保持

            // 閉じるアニメーション開始イベントを発行（IsOpenはまだtrue）
            OnConfirmed?.Invoke(availableCards);
        }

        /// <summary>close失敗時は停止と確定済みカードを保ち、再試行を許可する。</summary>
        public void CancelConfirmation()
        {
            if (IsOpen) IsConfirming = false;
        }

        /// <summary>
        /// カスタム画面の閉じる処理を完了する
        /// アニメーション完了後に呼ばれ、IsOpenをfalseにする
        /// </summary>
        public void CompleteClose()
        {
            if (!IsOpen) return;
            IsOpen = false;
            IsConfirming = false;
            customizationHistory.Clear();
        }

        /// <summary>
        /// 何も選択せずにカスタム画面を閉じる
        /// </summary>
        public void Cancel()
        {
            if (!IsOpen) return;

            // 選択中のカードを手札に戻す
            currentHand.AddRange(selectedCards);
            selectedCards.Clear();

            IsOpen = false;
            IsConfirming = false;
            OnScreenClosed?.Invoke(availableCards);
            customizationHistory.Clear();
        }

        /// <summary>
        /// カスタム画面を完全に閉じる（アニメーション完了後に呼ばれる）
        /// </summary>
        public void Close()
        {
            if (!IsOpen) return;

            IsOpen = false;
            IsConfirming = false;
            OnScreenClosed?.Invoke(availableCards);
            customizationHistory.Clear();
        }

        // 外部キャンセルで未消費に戻ったカードを、開いている画面の保持分にも反映する。
        // 実行動作は終了済みなので、以降の新選択では通常の待機カードとして扱う。
        internal void RestoreUnusedCard(Card card)
        {
            if (IsOpen) availableCards.Insert(0, card);
        }

        /// <summary>
        /// 使用可能カードをクリア（バトル終了時など）
        /// </summary>
        public void ClearAvailableCards()
        {
            availableCards.Clear();
        }

        /// <summary>
        /// 手札上限を変更
        /// </summary>
        public void SetMaxHandSize(int newMax)
        {
            if (newMax < 1) throw new ArgumentException("手札上限は1以上である必要があります", nameof(newMax));
            maxHandSize = newMax;
        }

        /// <summary>
        /// 最大選択枚数を変更
        /// </summary>
        public void SetMaxSelectionCount(int newMax)
        {
            if (newMax < 0) throw new ArgumentException("最大選択枚数は0以上である必要があります", nameof(newMax));
            maxSelectionCount = newMax;
        }

        /// <summary>
        /// 最大コストを変更
        /// </summary>
        public void SetMaxCost(int newMax)
        {
            if (newMax < 0) throw new ArgumentException("最大コストは0以上である必要があります", nameof(newMax));
            maxCost = newMax;
        }

        /// <summary>
        /// カードのコストを計算（同シリーズボーナス適用）
        /// </summary>
        private int CalculateCardCost(Card card)
        {
            var previous = selectedCards.Count > 0 ? selectedCards[selectedCards.Count - 1] : null;
            return CalculateCardCost(card, previous, selectedCards.Any(c => c.Series == CardSeries.None));
        }

        private static int CalculateCardCost(Card card, Card previous, bool hasNone)
        {
            // 専用効果による0だけを優先する。選択順には通常どおり含める。
            if (card.Modifier.ZeroCost) return 0;
            // Noneの系統扱いは仕様未確定のため、既存の「選択済みにNoneがあれば割引」を維持する。
            bool discounted = card.Series == CardSeries.None
                ? hasNone
                : previous != null && previous.Series == card.Series;
            // 最新のゲーム全体仕様第5節: 連続選択の割引は最低1。
            int cost = card.GetFinalCost();
            return discounted ? Math.Max(1, cost - 1) : cost;
        }

        /// <summary>
        /// 現在選択中のカードの合計コストを取得
        /// </summary>
        public int GetTotalUsedCost()
        {
            int totalCost = 0;
            Card previous = null;
            bool hasNone = false;
            foreach (var card in selectedCards)
            {
                totalCost += CalculateCardCost(card, previous, hasNone);
                previous = card;
                hasNone |= card.Series == CardSeries.None;
            }
            return totalCost;
        }

        // ========== カスタマイズ互換性チェック ==========

        /// <summary>
        /// カスタマイズモードで、現在の選択状態に対して候補カードが追加可能かを判定する。
        /// 超越・調律・融合のいずれかが成立する可能性があれば true を返す。
        /// </summary>
        /// <param name="currentSelection">既に選択済みのカード</param>
        /// <param name="candidate">追加候補のカード</param>
        public bool IsCompatibleWithCurrentSelection(IReadOnlyList<Card> currentSelection, Card candidate)
        {
            if (candidate == null) return false;
            if (currentSelection == null || currentSelection.Count == 0) return true;

            var first = currentSelection[0];

            if(currentSelection.Count!=1)return false;
            if(CanExceed(first,candidate))return true;
            if(ReferenceEquals(first,candidate))return false;
            if(tuningSystem!=null&&IsTuningMaterial(first)!=IsTuningMaterial(candidate))
                return PreviewCustomization(new[]{first,candidate}).CanExecute;
            return fusionSystem!=null&&fusionSystem.Validate(new[]{first,candidate}).IsValid;

        }

        /// <summary>確定と共通の判定。素材・デッキ・履歴には触れず、独立した結果を返す。</summary>
        public CustomizationPreview PreviewCustomization(IReadOnlyList<Card> materials)
        {
            if (!IsOpen || IsConfirming)
                return CustomizationPreview.Invalid("加工できる画面状態ではありません");
            if (materials == null || materials.Count != 2)
                return CustomizationPreview.Invalid("素材を2枚選んでください");
            if (!HasMaterialCopies(materials))
                return CustomizationPreview.Invalid("使用予定の選択を解除し、手札の別々の素材を選んでください");

            // 現在の確定経路と同じ優先順。プレビューから素材の可変情報を共有しない。
            var copies = materials.Select(c => c.Clone()).ToArray();
            var a = copies[0]; var b = copies[1];
            if (copies.Length == 2 && exceedSystem != null && exceedSystem.Validate(a, b).IsValid)
            {
                if (!exceedSystem.HasResultDefinition(a))
                    return CustomizationPreview.Undefined(CustomizationOperation.Exceed, "上位カードの性能が未定義です");
                var result = exceedSystem.Execute(a, b);
                return result.IsSuccess ? CustomizationPreview.Ready(CustomizationOperation.Exceed, result.ResultCard) :
                    CustomizationPreview.Undefined(CustomizationOperation.Exceed, result.ErrorMessage);
            }
            if (copies.Length == 2 && IsTuningMaterial(a) != IsTuningMaterial(b))
            {
                if (tuningSystem == null) return CustomizationPreview.Invalid("調律システムが設定されていません");
                var target = IsTuningMaterial(a) ? b : a;
                var source = IsTuningMaterial(a) ? a : b;
                var validation = tuningSystem.Validate(target, source);
                if (!validation.IsValid) return CustomizationPreview.Invalid(validation.ErrorMessage, CustomizationOperation.Tuning);
                var result = tuningSystem.Execute(target, source);
                return result.IsSuccess ? CustomizationPreview.Ready(CustomizationOperation.Tuning, result.ResultCard) :
                    result.IsUndefined ? CustomizationPreview.Undefined(CustomizationOperation.Tuning, result.ErrorMessage) :
                    CustomizationPreview.Invalid(result.ErrorMessage, CustomizationOperation.Tuning);
            }
            var materialError=FusionMaterialError(copies);
            if(materialError!=null)return CustomizationPreview.Invalid(materialError,CustomizationOperation.Fusion);
            if (fusionSystem == null) return CustomizationPreview.Invalid("融合システムが設定されていません");
            var fusionValidation = fusionSystem.Validate(copies);
            if (!fusionValidation.IsValid)
            {
                if (copies.Length == 2 && a.Id == b.Id && exceedSystem != null)
                    return CustomizationPreview.Invalid(exceedSystem.Validate(a, b).ErrorMessage, CustomizationOperation.Exceed);
                return CustomizationPreview.Invalid(fusionValidation.ErrorMessage, CustomizationOperation.Fusion);
            }
            var fusion = fusionSystem.Execute(copies);
            return fusion.IsSuccess ? CustomizationPreview.Ready(CustomizationOperation.Fusion, fusion.ResultCard) :
                CustomizationPreview.Undefined(CustomizationOperation.Fusion, "融合先カードの性能が未定義です");
        }

        /// <summary>表示時の結果を使い回さず、最新の素材で再検証して確定する。</summary>
        public CustomizationPreview ExecuteCustomization(IReadOnlyList<Card> materials)
        {
            var preview = PreviewCustomization(materials);
            if (!preview.CanExecute) return preview;
            // 成功通知でView側の選択リストが消えるため、先に素材を確定する。
            var selected = materials.ToArray();
            switch (preview.Operation)
            {
                case CustomizationOperation.Exceed:
                    var exceeded = ExecuteExceed(selected[0], selected[1]);
                    return exceeded.IsSuccess ? CustomizationPreview.Ready(preview.Operation, exceeded.ResultCard) :
                        CustomizationPreview.Invalid(exceeded.ErrorMessage, preview.Operation);
                case CustomizationOperation.Tuning:
                    var tuned = ExecuteTuning(selected.First(c => !IsTuningMaterial(c)),
                        selected.First(IsTuningMaterial));
                    return tuned.IsSuccess ? CustomizationPreview.Ready(preview.Operation, tuned.ResultCard) :
                        tuned.IsUndefined ? CustomizationPreview.Undefined(preview.Operation, tuned.ErrorMessage) :
                        CustomizationPreview.Invalid(tuned.ErrorMessage, preview.Operation);
                default:
                    var fused = ExecuteFusion(selected);
                    return fused.IsSuccess ? CustomizationPreview.Ready(preview.Operation, fused.ResultCard) :
                        CustomizationPreview.Invalid(fused.ErrorMessage, preview.Operation);
            }
        }

        // ========== カスタマイズ操作 ==========

        // 同じ参照が複数枠に入る場合も、要求された枚数だけ手札に存在することを確認する。
        private bool HasMaterialCopies(IEnumerable<Card> materials)
        {
            var remaining = new List<Card>(currentHand);
            foreach (var card in materials)
            {
                if (card == null || !remaining.Remove(card)) return false;
            }
            return true;
        }

        private CustomizationHistory CaptureCustomization(IEnumerable<Card> materials)
        {
            var remaining = new List<Card>(materials);
            var slots = new List<HandSlot>();
            foreach (var card in currentHand)
            {
                bool consumed = remaining.Remove(card);
                slots.Add(new HandSlot { Original = card, MaterialSnapshot = consumed ? card.Clone() : null });
            }
            return new CustomizationHistory { HandBefore = slots };
        }

        private void RecordCustomization(CustomizationHistory history, Card result)
        {
            history.Result = result;
            customizationHistory.Add(history);
        }

        /// <summary>最新の加工だけを取り消す。無関係な選択や確定済みカードは維持する。</summary>
        public bool TryUndoCustomization()
        {
            if (!CanUndoCustomization) return false;
            return UndoCustomizationAt(customizationHistory.Count - 1);
        }
        private bool UndoCustomizationAt(int historyIndex)
        {
            var history = customizationHistory[historyIndex];
            int selectedIndex = selectedCards.IndexOf(history.Result);
            if (selectedIndex >= 0)
            {
                // 既存の選択解除と同じ順序で、結果カード以降を末尾から戻す。
                for (int i = selectedCards.Count - 1; i >= selectedIndex; i--)
                    TryDeselectCard(selectedCards[i]);
            }
            currentHand.Remove(history.Result);
            customizationHistory.RemoveAt(historyIndex);

            var remaining = new List<Card>(currentHand);
            var restoredHand = new List<Card>();
            foreach (var slot in history.HandBefore)
            {
                if (slot.MaterialSnapshot != null)
                {
                    var restored = slot.MaterialSnapshot.Clone();
                    restoredHand.Add(restored);
                    foreach (var conversion in previewConversions)
                        if (ReferenceEquals(conversion.Current, slot.Original)) conversion.Current = restored;
                    for (int i = 0; i < previewCopies.Count; i++)
                        if (ReferenceEquals(previewCopies[i], slot.Original)) previewCopies[i] = restored;
                    // 再加工前の生成物を復元した場合、さらに前のUndo対象も差し替える。
                    foreach (var earlier in customizationHistory)
                    {
                        if (ReferenceEquals(earlier.Result, slot.Original)) earlier.Result = restored;
                        foreach (var earlierSlot in earlier.HandBefore)
                            if (ReferenceEquals(earlierSlot.Original, slot.Original)) earlierSlot.Original = restored;
                    }
                }
                else if (remaining.Remove(slot.Original))
                {
                    restoredHand.Add(slot.Original);
                }
            }
            // 加工時は選択中で、後から手札へ戻った無関係なカードも失わない。
            restoredHand.AddRange(remaining);
            currentHand.Clear();
            currentHand.AddRange(restoredHand);
            OnCustomizationUndone?.Invoke();
            return true;
        }

        public bool IsTuningMaterial(Card card) => TuningSystem.IsMaterial(card);
        private string FusionMaterialError(IReadOnlyList<Card> cards) => FusionSystem.MaterialRoleError(cards);

        /// <summary>加工の取り消し後、手札と選択表示を再同期するための通知</summary>
        public event Action OnCustomizationUndone;

        /// <summary>融合レシピの完全一致を確認し、部分選択中の実行を防ぐ</summary>
        public bool CanFuse(IReadOnlyList<Card> materials)
        {
            return FusionMaterialError(materials)==null&&fusionSystem != null && fusionSystem.Validate(materials).IsValid;
        }

        /// <summary>同名・同段階の素材で超越できるかを検証する</summary>
        public bool CanExceed(Card cardA, Card cardB)
        {
            return exceedSystem != null && exceedSystem.Validate(cardA, cardB).IsValid;
        }

        /// <summary>
        /// 超越を実行する（同名カード2枚 → 上位グレードカード1枚）
        /// </summary>
        /// <param name="cardA">超越素材カード1（手札にあること）</param>
        /// <param name="cardB">超越素材カード2（同名・手札にあること）</param>
        public ExceedResult ExecuteExceed(Card cardA, Card cardB)
        {
            if (!IsOpen || IsConfirming) return ExceedResult.Fail("加工できる画面状態ではありません");
            if (exceedSystem == null)
                return ExceedResult.Fail("超越システムが設定されていません");
            if (!HasMaterialCopies(new[] { cardA, cardB }))
                return ExceedResult.Fail("指定カードが手札にありません");

            var history = CaptureCustomization(new[] { cardA, cardB });
            var result = exceedSystem.Execute(cardA, cardB);
            if (result.IsSuccess)
            {
                // 最初の素材カードの位置に結果カードを挿入
                int insertIdx = currentHand.IndexOf(cardA);
                currentHand.Remove(cardA);
                currentHand.Remove(cardB);
                if (insertIdx >= 0 && insertIdx <= currentHand.Count)
                    currentHand.Insert(insertIdx, result.ResultCard);
                else
                    currentHand.Add(result.ResultCard);
                RecordCustomization(history, result.ResultCard);
                OnExceeded?.Invoke(result.ResultCard);
            }
            return result;
        }

        /// <summary>
        /// 調律を実行する（調律カードを対象カードに適用して追加効果を付与）
        /// </summary>
        /// <param name="targetCard">調律対象カード（手札にあること）</param>
        /// <param name="tuningCard">調律素材カード（手札にあり素材適性を持つこと）</param>
        public TuningResult ExecuteTuning(Card targetCard, Card tuningCard)
        {
            if (!IsOpen || IsConfirming) return TuningResult.Fail("加工できる画面状態ではありません");
            if (tuningSystem == null)
                return TuningResult.Fail("調律システムが設定されていません");
            if (!currentHand.Contains(targetCard) || !currentHand.Contains(tuningCard))
                return TuningResult.Fail("指定カードが手札にありません");

            var history = CaptureCustomization(new[] { targetCard, tuningCard });
            var result = tuningSystem.Execute(targetCard, tuningCard);
            if (result.IsSuccess)
            {
                currentHand.Remove(tuningCard);
                int idx = currentHand.IndexOf(targetCard);
                if (idx >= 0)
                    currentHand[idx] = result.ResultCard;
                RecordCustomization(history, result.ResultCard);
                OnTuned?.Invoke(result.ResultCard);
            }
            return result;
        }

        /// <summary>
        /// 融合を実行する（複数カード → 新カード）
        /// </summary>
        /// <param name="materials">融合素材カードリスト（すべて手札にあること）</param>
        public FusionResult ExecuteFusion(IReadOnlyList<Card> materials)
        {
            if (!IsOpen || IsConfirming) return FusionResult.Fail("加工できる画面状態ではありません");
            if (fusionSystem == null)
                return FusionResult.Fail("融合システムが設定されていません");
            if (materials == null || materials.Count != 2)
                return FusionResult.Fail("素材は2枚固定です");
            if (!HasMaterialCopies(materials))
                return FusionResult.Fail("指定カードが手札にありません");

            var materialError=FusionMaterialError(materials);
            if(materialError!=null)return FusionResult.Fail(materialError);
            var history = CaptureCustomization(materials);
            var result = fusionSystem.Execute(materials);
            if (result.IsSuccess)
            {
                // 最初の素材カードの位置に結果カードを挿入
                int insertIdx = currentHand.IndexOf(materials[0]);
                foreach (var card in materials)
                    currentHand.Remove(card);
                if (insertIdx >= 0 && insertIdx <= currentHand.Count)
                    currentHand.Insert(insertIdx, result.ResultCard);
                else
                    currentHand.Add(result.ResultCard);
                RecordCustomization(history, result.ResultCard);
                OnFusionExecuted?.Invoke(materials.ToArray(),result.ResultCard);
                OnFused?.Invoke(result.ResultCard);
            }
            return result;
        }

        /// <summary>
        /// 超越成功時のイベント
        /// </summary>
        public event Action<Card> OnExceeded;

        /// <summary>
        /// 調律成功時のイベント
        /// </summary>
        public event Action<Card> OnTuned;

        /// <summary>
        /// 融合成功時のイベント
        /// </summary>
        public event Action<Card> OnFused;
        public event Action<IReadOnlyList<Card>,Card> OnFusionExecuted;

        /// <summary>
        /// カスタム画面を開いた時のイベント
        /// </summary>
        public event Action<List<Card>> OnScreenOpened;

        /// <summary>
        /// 確定ボタンが押された時のイベント（アニメーション開始）
        /// </summary>
        public event Action<List<Card>> OnConfirmed;

        /// <summary>
        /// カスタム画面を閉じた時のイベント（アニメーション完了後）
        /// </summary>
        public event Action<List<Card>> OnScreenClosed;

        /// <summary>
        /// カードを選択した時のイベント
        /// </summary>
        public event Action<Card> OnCardSelected;

        /// <summary>
        /// カードの選択を解除した時のイベント
        /// </summary>
        public event Action<Card> OnCardDeselected;

        /// <summary>
        /// 選択失敗時のイベント
        /// </summary>
        public event Action<string> OnSelectionFailed;
    }
    public enum CustomizationOperation { None, Exceed, Tuning, Fusion }
    public enum CustomizationPreviewStatus { Invalid, Undefined, Ready }

    /// <summary>未成立・定義不足と、表示可能な確定性能を区別する。</summary>
    public sealed class CustomizationPreview
    {
        public CustomizationOperation Operation { get; }
        public CustomizationPreviewStatus Status { get; }
        public Card ResultCard { get; }
        public string Reason { get; }
        public bool CanExecute => Status == CustomizationPreviewStatus.Ready;
        private CustomizationPreview(CustomizationOperation operation, CustomizationPreviewStatus status, Card result, string reason)
        { Operation = operation; Status = status; ResultCard = result?.Clone(); Reason = reason; }
        public static CustomizationPreview Ready(CustomizationOperation operation, Card result)
            => new CustomizationPreview(operation, CustomizationPreviewStatus.Ready, result, null);
        public static CustomizationPreview Invalid(string reason, CustomizationOperation operation = CustomizationOperation.None)
            => new CustomizationPreview(operation, CustomizationPreviewStatus.Invalid, null, reason);
        public static CustomizationPreview Undefined(CustomizationOperation operation, string reason)
            => new CustomizationPreview(operation, CustomizationPreviewStatus.Undefined, null, reason);
    }

    /// <summary>
    /// 1戦闘内の耐性変身の仮選択・確定・使用済みID。
    /// 防御と手札上限を仮反映し、追加ドローの取消を所有する。
    /// </summary>
    public sealed class TransformationSelectionState : IDisposable
    {
        private readonly PlayerCharacter player;
        private readonly CustomScreenSystem screen;
        private Dictionary<string, TransformationDefenseDefinition> available = new Dictionary<string, TransformationDefenseDefinition>(StringComparer.Ordinal);
        private readonly HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
        private TransformationDefenseDefinition pending;
        private bool configured, confirmedThisOpening, disposed;
        private readonly int baseHandSize;
        private int activeHandBonus;
        /// <summary>呼出元が解放済みとして設定した順序の一覧。使用済みも残し、IsUsedで選択可否を確認する。</summary>
        public IReadOnlyList<TransformationDefenseDefinition> AvailableDefinitions { get; private set; }
            = Array.AsReadOnly(new TransformationDefenseDefinition[0]);
        /// <summary>仮選択の変更が完了し、カード選択とプレビュー能力を表示へ同期できる通知。</summary>
        public event Action OnPreviewChanged;
        public bool PresentationEnabled { get; private set; }
        public bool ShortPresentation { get; set; }
        public int ActivationFramesRemaining { get; private set; }
        public int ActivationDurationFrames { get; private set; }
        public int ReleaseFramesRemaining { get; private set; }
        public bool IsActivating => ActivationFramesRemaining>0;
        public int RemainingPhases => player.RemainingTransformationPhases;
        public bool HasActive => player.HasTransformationDefense;
        public string ActiveStatusText => HasActive?(ActiveId??"変身")+" 残り "+RemainingPhases+" 回":"変身なし（残り0回）";
        public string CustomStatusText => pending==null?ActiveStatusText:ActiveStatusText+"\n仮選択 "+pending.Id+"（確定後3回）";
        internal event Action OnActivationPresentation;
        public void EnablePresentation() { if(!disposed)PresentationEnabled=true; }
        internal void AdvancePresentationFrame()
        {
            if(disposed)return;
            if(ReleaseFramesRemaining>0)ReleaseFramesRemaining--;
            if(!screen.IsOpen&&ActivationFramesRemaining>0)ActivationFramesRemaining--;
        }
        public string PendingId => pending?.Id;
        public string ActiveId { get; private set; }
        public TransformationAttackDefinition ActiveAttack => ActiveId != null && available.TryGetValue(ActiveId, out var definition) ? definition.Attack : null;
        public TransformationAttackDefinition PreviewAttack => pending != null ? pending.Attack : ActiveAttack;
        public IReadOnlyList<string> UsedIds => used.OrderBy(id => id, StringComparer.Ordinal).ToArray();
        public bool IsUsed(string id) => id != null && used.Contains(id);
        public TransformationSelectionState(PlayerCharacter player, CustomScreenSystem screen)
        {
            this.player = player ?? throw new ArgumentNullException(nameof(player));
            this.screen = screen ?? throw new ArgumentNullException(nameof(screen));
            baseHandSize = screen.MaxHandSize;
            screen.Commands.AttachTransformations(this);
            screen.OnScreenOpened += OnOpened;
            screen.OnConfirmed += OnConfirmed;
            screen.OnScreenClosed += OnClosed;
            player.OnTransformationDefenseEnded += OnDefenseEnded;
        }
        // 呼出元が解放済みの定義を渡す。使用後の差替え・ID再定義で再使用を許可しない。
        public void Configure(IEnumerable<TransformationDefenseDefinition> definitions)
        {
            if (disposed || configured) throw new InvalidOperationException("変身定義は戦闘ごとに一度だけ設定できます");
            if (definitions == null) throw new ArgumentNullException(nameof(definitions));
            var next = new Dictionary<string, TransformationDefenseDefinition>(StringComparer.Ordinal);
            var ordered = new List<TransformationDefenseDefinition>();
            foreach (var definition in definitions)
            {
                if (definition == null) throw new ArgumentException("変身定義がnullです", nameof(definitions));
                next.Add(definition.Id, definition);
                ordered.Add(definition);
            }
            available = next;
            AvailableDefinitions = ordered.AsReadOnly();
            configured = true;
        }
        public bool TryPreview(string id)
        {
            if (player.HasAura || disposed || !screen.IsOpen || screen.IsConfirming || confirmedThisOpening || id == null ||
                used.Contains(id) || !available.TryGetValue(id, out var definition)) return false;
            if (pending?.Id == id) return true;
            int limit = checked(baseHandSize + definition.HandSizeBonus);
            while (screen.SelectedCards.Count > 0)
                screen.TryDeselectCard(screen.SelectedCards[screen.SelectedCards.Count - 1]);
            screen.PreviewHandLimit(limit, definition);
            pending = definition;
            // 確定済みの変身・残回数には触れず、仮反映だけを置き換える。
            player.SetTransformationPreview(definition.Resistances);
            OnPreviewChanged?.Invoke();
            return true;
        }
        /// <summary>選択カードを末尾から一枚解除し、空になった次の操作で変身仮選択を取り消す。</summary>
        public bool TryCancelPending()
        {
            if (disposed || !screen.IsOpen || screen.IsConfirming || confirmedThisOpening || pending == null) return false;
            if (screen.SelectedCards.Count > 0)
                return screen.TryDeselectCard(screen.SelectedCards[screen.SelectedCards.Count - 1]);
            DiscardPending();
            return true;
        }
        private void DiscardPending()
        {
            bool changed = pending != null;
            if (changed) screen.CancelPreviewHandLimit(checked(baseHandSize + activeHandBonus));
            pending = null;
            player.SetTransformationPreview(null);
            if (changed) OnPreviewChanged?.Invoke();
        }
        private void OnOpened(List<Card> hand)
        {
            DiscardPending();
            confirmedThisOpening = false;
        }
        private void OnConfirmed(List<Card> cards)
        {
            if (disposed || confirmedThisOpening) return;
            confirmedThisOpening = true;
            var definition = pending;
            screen.CommitPreviewDraws(definition);
            if (definition != null) activeHandBonus = definition.HandSizeBonus;
            DiscardPending();
            if (definition == null) return;
            player.BeginTransformationDefense(definition.Resistances, definition.Weakness);
            ActiveId = definition.Id;
            used.Add(definition.Id);
            if(PresentationEnabled){
                ReleaseFramesRemaining=0;ActivationDurationFrames=ShortPresentation?12:60;
                ActivationFramesRemaining=ActivationDurationFrames;OnActivationPresentation?.Invoke();
            }
        }
        private void OnClosed(List<Card> cards)
        {
            if (pending != null)
                while (screen.SelectedCards.Count > 0) screen.TryDeselectCard(screen.SelectedCards[screen.SelectedCards.Count - 1]);
            DiscardPending();
        }
        private void OnDefenseEnded()
        {
            if(PresentationEnabled&&ActiveId!=null)ReleaseFramesRemaining=12;
            ActivationFramesRemaining=0;
            ActiveId = null;
            activeHandBonus = 0;
            screen.ClearActiveCardConversion();
            DiscardPending();
            screen.SetMaxHandSize(baseHandSize);
            // 強制解除・期間切れで使用済みIDを取り消さない。
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ActivationFramesRemaining=ReleaseFramesRemaining=0;OnActivationPresentation=null;
            screen.OnScreenOpened -= OnOpened;
            screen.OnConfirmed -= OnConfirmed;
            screen.OnScreenClosed -= OnClosed;
            player.OnTransformationDefenseEnded -= OnDefenseEnded;
            DiscardPending();
            ActiveId = null;
            screen.ClearActiveCardConversion();
        }
    }
}
