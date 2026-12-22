using System;
using System.Collections;
using MiniChess.Client.Common;
using MiniChess.Core.Common;
using MiniChess.Core.State;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniChess.Client.UI
{
    // 턴의 주인과 같은 색으로 상단을 밝힌다. 시간을 표시하는 온라인 게이지와 보드는 가리지 않는다.
    public partial class TopBarView
    {
        private Func<Team, Color> _teamColor;
        private (int Match, int Turn, Team Owner)? _shownTurn;
        private HudAccent _aura;
        private HudAccent _line;
        private HudAccent _left;
        private HudAccent _right;
        private Coroutine _transition;
        private Vector2 _rest;

        private void BuildTurnBanner(Func<Team, Color> teamColor)
        {
            _teamColor = teamColor;
            Bar.GetComponent<Image>().color = new Color32(18, 16, 31, 242);
            _aura = HudAccent.Band(Bar, Color.clear);
            _aura.rectTransform.sizeDelta = new Vector2(-218f, 0f);
            _aura.transform.SetAsFirstSibling();
            _line = HudAccent.Band(Bar, Color.white);
            _line.rectTransform.anchorMax = Vector2.right;
            _line.rectTransform.sizeDelta = new Vector2(0f, 4f);
            _line.rectTransform.anchoredPosition = Vector2.up * 2f;
            _line.transform.SetSiblingIndex(1);

            _left = HudAccent.Jewel(Bar, Vector2.one * 0.5f, Vector2.zero, 29f, Color.white);
            _right = HudAccent.Jewel(Bar, Vector2.one * 0.5f, Vector2.zero, 29f, Color.white);
            turnText.enableAutoSizing = true;
            turnText.fontSizeMin = 24f;
            turnText.fontSizeMax = 49f;
            turnText.rectTransform.sizeDelta = new Vector2(416f, 63f);
            roundText.alignment = TextAlignmentOptions.Left;
            HudPress.Attach(infoButton);
            infoButton.targetGraphic.color = new Color32(54, 45, 78, 146);
            var border = infoButton.transform.Find("Border")?.GetComponent<Image>();
            if (border != null)
                border.color = new Color32(154, 138, 193, 133);
        }

        private void RefreshTurnBanner(GameState state)
        {
            bool battle = state?.Phase == GamePhase.Battle && !state.IsGameOver;
            if (!battle)
            {
                _shownTurn = null;
                StopTransition();
                _aura.enabled = _line.enabled = _left.enabled = _right.enabled = false;
            }
            bool opponent = _opponentText.gameObject.activeSelf;
            roundText.alignment = opponent ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
            roundText.fontSize = opponent ? 32f : 43f;
            UiFactory.Place(roundText.rectTransform, opponent ? new Vector2(0.5f, 1f) : Vector2.up,
                opponent ? new Vector2(0f, -3f) : new Vector2(36f, -31f), new Vector2(opponent ? 400f : 238f, opponent ? 37f : 62f));
            _rest = new Vector2(0f, opponent ? -39f : -29f);
            if (!battle)
            {
                turnText.rectTransform.anchoredPosition = _rest;
                return;
            }

            var turn = (_session.MatchId, state.TurnNumber, state.CurrentTeam);
            if (_shownTurn == turn)
                return;
            StopTransition();
            _shownTurn = turn;
            _aura.enabled = _line.enabled = _left.enabled = _right.enabled = true;
            Color team = _teamColor(state.CurrentTeam);
            _line.color = _left.color = _right.color = Color.Lerp(team, Color.white, 0.38f);
            _aura.color = new Color(team.r, team.g, team.b, 0.26f);
            if (isActiveAndEnabled)
                _transition = StartCoroutine(BeginTurn());
            else
                DrawBanner(1f);
        }

        private void StopTransition()
        {
            if (_transition != null)
                StopCoroutine(_transition);
            _transition = null;
            turnText.rectTransform.localScale = Vector3.one;
        }

        private IEnumerator BeginTurn()
        {
            float start = Time.unscaledTime;
            for (float t = 0f; t < 1f; t = (Time.unscaledTime - start) / 0.85f)
            {
                DrawBanner(t);
                yield return null;
            }
            DrawBanner(1f);
            _transition = null;
        }

        private void DrawBanner(float t)
        {
            float enter = Ease.OutCubic(Mathf.Min(t * 4f, 1f));
            float settle = Ease.OutQuad(Mathf.Clamp01((t - 0.28f) / 0.72f));
            float flare = enter * (1f - settle);
            _aura.canvasRenderer.SetAlpha(0.54f + flare * 0.46f);
            _line.rectTransform.localScale = new Vector3(0.38f + enter * 0.62f, 1f + flare, 1f);
            float x = 237f + 24f * (1f - enter) + flare * 10f;
            float y = _rest.y + 32f;
            _left.rectTransform.anchoredPosition = new Vector2(-x, y);
            _right.rectTransform.anchoredPosition = new Vector2(x, y);
            _left.rectTransform.localScale = _right.rectTransform.localScale = Vector3.one * (1f + 0.55f * flare);
            turnText.rectTransform.anchoredPosition = _rest + new Vector2(0f, -14f * (1f - enter));
            turnText.rectTransform.localScale = Vector3.one * (1f + 0.065f * flare);
        }
    }
}
