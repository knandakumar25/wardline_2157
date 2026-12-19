#nullable enable
using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// Base for optional side-scrolling city operations launched from the open world.
    /// Reuses <see cref="CodeLevel"/> geometry/actor building, shows its own results panel,
    /// and stores the reward on the account save slot without modifying campaign progression.
    /// </summary>
    public abstract class CityOperationMission : CodeLevel
    {
        private TMP_Text _resultText = null!;
        private Button _continue = null!;
        private TMP_Text _continueLabel = null!;
        private readonly string _token = Guid.NewGuid().ToString();
        private bool _saved;

        protected abstract string OperationId { get; }
        protected override bool IsCityOperation => true;
        protected override int MissionNumber => 0;

        /// <summary>Starts the operation results cue and persists the reward before returning to the city.</summary>
        protected override void OnCityOperationFinished(int score)
        {
            WardlineScore.Play(WardlineScore.Results, this);
            BuildResults();
            _ = SaveRewardAsync();
        }

        private void BuildResults()
        {
            var layerGo = new GameObject("OperationResults");
            layerGo.transform.SetParent(transform, false);
            var canvas = layerGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5500;
            var scaler = layerGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            layerGo.AddComponent<GraphicRaycaster>();

            var panelGo = new GameObject("ResultsPanel");
            panelGo.transform.SetParent(layerGo.transform, false);
            var rect = panelGo.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(-320f, -110f);
            rect.offsetMax = new Vector2(320f, 110f);
            var bg = panelGo.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.06f, 0.11f, 0.95f);

            var layout = panelGo.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(20, 20, 16, 16);
            layout.spacing = 12f;

            var resGo = new GameObject("ResultText");
            resGo.transform.SetParent(panelGo.transform, false);
            _resultText = resGo.AddComponent<TextMeshProUGUI>();
            _resultText.fontSize = 22f;
            _resultText.color = Color.white;
            _resultText.alignment = TextAlignmentOptions.Center;

            var btnGo = new GameObject("OperationContinue");
            btnGo.transform.SetParent(panelGo.transform, false);
            var btnRect = btnGo.AddComponent<RectTransform>();
            btnRect.sizeDelta = new Vector2(260f, 44f);
            var btnImg = btnGo.AddComponent<Image>();
            btnImg.color = new Color(0.11f, 0.28f, 0.42f, 1f);
            _continue = btnGo.AddComponent<Button>();
            _continue.interactable = false;
            _continue.onClick.AddListener(OnContinue);

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(btnGo.transform, false);
            var lblRect = lblGo.AddComponent<RectTransform>();
            lblRect.anchorMin = Vector2.zero;
            lblRect.anchorMax = Vector2.one;
            lblRect.offsetMin = Vector2.zero;
            lblRect.offsetMax = Vector2.zero;
            _continueLabel = lblGo.AddComponent<TextMeshProUGUI>();
            _continueLabel.fontSize = 18f;
            _continueLabel.color = Color.white;
            _continueLabel.alignment = TextAlignmentOptions.Center;
        }

        /// <summary>
        /// Settles this operation's clear on the save slot: pays the first-clear Sparks or a repeat's credits and records
        /// the clear for the city that owns the operation, in one commit tied to this run's token. On failure the results
        /// panel offers Retry; with no campaign slot (preview play) nothing is saved and the panel just returns.
        /// </summary>
        private async Task SaveRewardAsync()
        {
            _continue.interactable = false;
            _continueLabel.text = WorldText.Get("Saving campaign…");
            _resultText.text = WorldText.Get("Operation complete");
            int session = SessionManager.Instance?.CurrentSessionId ?? -1;
            bool ok = session <= 0;
            string reward = "";
            if (!ok)
            {
                try
                {
                    // One receipt-backed commit pays the first-clear Sparks or a repeat's credits and records the
                    // clear in the record of the city that owns this operation. Retrying with the same token cannot pay twice.
                    var receipt = await WorldTransactionService.CompleteOperationAsync(session, OperationId, _token, OperativeRoster.Current.Active);
                    ok = receipt.Status is TransactionStatus.Success or TransactionStatus.AlreadyCommitted;
                    if (ok && receipt.Status == TransactionStatus.Success) reward = receipt.Details;
                }
                catch (Exception)
                {
                    ok = false;
                }
            }

            if (_continue == null) return;
            _saved = ok;
            _continue.interactable = true;
            _continueLabel.text = WorldText.Get(ok ? "Return" : "Retry");
            if (!ok) _resultText.text = WorldText.Get("Save failed. Retry to continue.");
            else if (reward.Length > 0) _resultText.text = WorldText.Get("Operation complete") + "\n" + reward;
        }

        private void OnContinue()
        {
            if (!_saved) { _ = SaveRewardAsync(); return; }
            FrontEndHost.Instance?.Load(WorldCatalog.Scene);
        }
    }
}
