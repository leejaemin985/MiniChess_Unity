using MiniChess.Core.Common;
using UnityEngine;

namespace MiniChess.Client.Common
{
    /// <summary>
    /// 유닛과 장애물의 체력 바. 유닛은 팀 문양과 1/4 눈금을 붙이고 보호막을 별도 줄에 그린다.
    /// 두 줄 모두 최대 HP 기준이며 확정 전에 줄어들 구간만 금색으로 덮는다.
    /// </summary>
    public class UnitHpBar : MonoBehaviour
    {
        private static readonly Color BackColor = new Color(0.06f, 0.06f, 0.08f, 0.85f);
        private static readonly Color HpColor = new Color(0.4f, 0.8f, 0.5f);
        private static readonly Color Ink = new Color32(20, 16, 34, 255);
        private static readonly Color ShieldColor = new Color32(162, 252, 255, 255);
        private static readonly Color PreviewColor = new Color32(255, 210, 95, 255);
        private static Sprite _white;

        private SpriteRenderer _back;
        private SpriteRenderer _hp;
        private SpriteRenderer _glint;
        private SpriteRenderer _shieldBack;
        private SpriteRenderer _shield;
        private SpriteRenderer _loss;
        private SpriteRenderer _shieldLoss;
        private int _current;
        private int _shieldPoints;
        private int _max;
        private float _width;
        private float _height;

        private float Inner => _width - _height * 0.4f;
        private float ShieldY => _height * 0.72f;
        private float ShieldThickness => _height * 0.36f;

        /// <summary>바 중심에서 보호막을 포함한 윗변까지의 거리. 빌보드 위 배지와 피해 숫자의 기준.</summary>
        public float Top => _height * (_shieldPoints > 0 ? 1.05f : 0.5f);

        /// <param name="width">바 폭(월드 단위). 테두리 포함.</param>
        /// <param name="sortingOrder">얼굴, 상태 배지와 겹칠 때의 정렬 기준.</param>
        public static UnitHpBar Create(Transform parent, float width, float height, int sortingOrder = 15)
        {
            var root = new GameObject("HpBar");
            root.transform.SetParent(parent, false);
            root.AddComponent<Billboard>();

            var bar = root.AddComponent<UnitHpBar>();
            bar._width = width;
            bar._height = height;
            bar._back = bar.CreatePart("Back", BackColor, sortingOrder);
            bar._hp = bar.CreatePart("Hp", HpColor, sortingOrder + 1);
            bar._back.transform.localScale = new Vector3(width, height, 1f);
            return bar;
        }

        public void Set(int hp, int maxHp, int shield)
        {
            _max = Mathf.Max(1, maxHp);
            _current = Mathf.Clamp(hp, 0, _max);
            _shieldPoints = Mathf.Max(0, shield);
            PreviewDamage(0, 0);
            float width = Inner * _current / _max;
            Place(_hp, -Inner * 0.5f, 0f, width, _height * 0.6f);
            if (_glint != null)
                Place(_glint, -Inner * 0.5f, _height * 0.23f, width, _height * 0.14f);
            SetShield();
        }

        // 유닛 생성 시 한 번 호출한다. 색 외에도 왼쪽에 1팀 마름모, 2팀 사각형을 둔다.
        public void Decorate(Team team, Color color)
        {
            bool diamond = team == Team.Player1;
            _back.color = Ink;
            _hp.color = Color.Lerp(color, diamond ? new Color32(110, 244, 255, 255) : new Color32(255, 107, 97, 255), 0.56f);
            int order = _hp.sortingOrder;
            _glint = CreatePart("Rim", new Color(1f, 1f, 1f, 0.54f), order + 1);
            for (int i = 1; i <= 3; i++)
            {
                var tick = CreatePart("Quarter", new Color(0.05f, 0.03f, 0.12f, 0.56f), order + 3);
                float width = _height * 0.12f;
                Place(tick, Inner * (i * 0.25f - 0.5f) - width * 0.5f, -_height * 0.105f, width, _height * 0.39f);
            }

            float size = _height * (diamond ? 0.96f : 1.04f);
            float center = -_width * 0.5f - _height * 0.5f;
            var frame = CreatePart("TeamFrame", Ink, order);
            var mark = CreatePart("Team", _hp.color, order + 1);
            Place(frame, center - size * 0.5f, 0f, size, size);
            Place(mark, center - size * 0.32f, 0f, size * 0.64f, size * 0.64f);
            if (diamond)
                frame.transform.localRotation = mark.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        private void SetShield()
        {
            if (_shieldPoints == 0)
            {
                if (_shield != null)
                    _shield.enabled = _shieldBack.enabled = false;
                return;
            }
            if (_shield == null)
            {
                _shieldBack = CreatePart("ShieldBack", Ink, _back.sortingOrder);
                _shield = CreatePart("Shield", ShieldColor, _hp.sortingOrder);
            }
            float width = Inner * _shieldPoints / Mathf.Max(_max, _shieldPoints);
            Place(_shieldBack, -_width * 0.5f, ShieldY, width + _height * 0.4f, _height * 0.66f);
            Place(_shield, -Inner * 0.5f, ShieldY, width, ShieldThickness);
        }

        public void PreviewDamage(int hpLoss, int shieldLoss)
        {
            Forecast(ref _loss, _current, hpLoss, 0f, _height * 0.6f);
            Forecast(ref _shieldLoss, _shieldPoints, shieldLoss, ShieldY, ShieldThickness);
        }

        private void Forecast(ref SpriteRenderer strip, int current, int loss, float y, float height)
        {
            if (loss <= 0 || current <= 0)
            {
                if (strip != null)
                    strip.enabled = false;
                return;
            }
            if (strip == null)
                strip = CreatePart("Forecast", PreviewColor, _hp.sortingOrder + 2);
            float unit = Inner / Mathf.Max(_max, current);
            float width = unit * Mathf.Min(current, loss);
            Place(strip, -Inner * 0.5f + unit * current - width, y, width, height);
        }

        public bool TryPick(Ray ray, out float distance)
        {
            distance = 0f;
            if (!isActiveAndEnabled || !new Plane(transform.forward, transform.position).Raycast(ray, out distance))
                return false;
            Vector3 p = transform.InverseTransformPoint(ray.GetPoint(distance));
            return p.x >= -_width * 0.5f - _height && p.x <= _width * 0.5f &&
                p.y >= -_height && p.y <= Top + _height * 0.5f;
        }

        private static void Place(SpriteRenderer fill, float left, float y, float width, float height)
        {
            fill.enabled = width > 0f;
            fill.transform.localScale = new Vector3(width, height, 1f);
            fill.transform.localPosition = new Vector3(left + width * 0.5f, y, -0.001f);
        }

        private SpriteRenderer CreatePart(string name, Color color, int order)
        {
            var part = new GameObject(name);
            part.transform.SetParent(transform, false);
            var renderer = part.AddComponent<SpriteRenderer>();
            renderer.sprite = White;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        /// <summary>1 x 1 월드 단위 흰 사각형(스케일로 크기를 정한다).</summary>
        private static Sprite White
        {
            get
            {
                if (_white == null)
                {
                    Texture2D texture = Texture2D.whiteTexture;
                    _white = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.width);
                    _white.name = "UnitHpBarWhite";
                }

                return _white;
            }
        }
    }
}
