using System.Collections.Generic;
using UnityEngine;

namespace MiniChess.Client.Units
{
    // 평면 자르기(BeginPlaneClip/EndPlaneClip, 실 관문 통과): 셰이더의 _PLANE_CLIP 변형으로 월드 평면 한쪽을 지우고 평면에 닿는 자리를 빛낸다.
    // 순간이동 노이즈처럼 쓰는 동안만 머티리얼을 복제한다. _ClipPlane 을 지원하지 않는 렌더러는 중심이 지우는 쪽에 있으면 통째로 숨긴다.
    // 몸체 아래 마법 실도 렌더러라 평면 자르기와 사본에 같이 들어가고, 월드 좌표 상태는 IWorldSpacePart 로 옮긴다.
    public partial class UnitBody
    {
        private static readonly int ClipPlaneId = Shader.PropertyToID("_ClipPlane");
        private static readonly int ClipGlowColorId = Shader.PropertyToID("_ClipGlowColor");
        private static readonly int ClipGlowWidthId = Shader.PropertyToID("_ClipGlowWidth");
        private const string PlaneClipKeyword = "_PLANE_CLIP";

        /// <summary>평면 자르기 중인 렌더러별 머티리얼(지원하지 않는 칸은 그대로)과 그 전 머티리얼. 자르는 중이 아니면 null.</summary>
        private Material[][] _clipMaterials;
        private Material[][] _clipRestore;
        private readonly List<Material> _clipClones = new List<Material>();
        private Vector3 _clipNormal;
        private Vector3 _clipPoint;

        /// <summary>
        /// 평면 자르기를 켠다: normal 쪽(지우는 쪽)으로 point 를 지나는 평면 너머를 지우고, 평면에 닿는 자리를 glowColor 로 glowWidth 폭만큼 빛낸다.
        /// 지금 머티리얼 중 _ClipPlane 을 지원하는 칸만 복제해 키워드를 켠다. 이미 켜져 있으면 평면만 바꾼다.
        /// </summary>
        public void BeginPlaneClip(Vector3 normal, Vector3 point, Color glowColor, float glowWidth)
        {
            if (_clipMaterials == null)
                CreateClipMaterials();

            _clipNormal = normal.normalized;
            _clipPoint = point;
            var plane = new Vector4(_clipNormal.x, _clipNormal.y, _clipNormal.z, -Vector3.Dot(_clipNormal, point));
            foreach (Material clone in _clipClones)
            {
                clone.SetVector(ClipPlaneId, plane);
                clone.SetColor(ClipGlowColorId, glowColor);
                clone.SetFloat(ClipGlowWidthId, glowWidth);
            }

            UpdatePlaneClip();
        }

        /// <summary>평면 자르기를 끄고 자르기 전 머티리얼로 되돌린 뒤 복제본을 지운다. 그 사이 다른 연출이 머티리얼을 바꿨으면 그것은 그대로 둔다.</summary>
        public void EndPlaneClip()
        {
            if (_clipMaterials == null)
                return;

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null)
                    continue;
                _renderers[i].enabled = true;
                if (SameMaterials(_renderers[i].sharedMaterials, _clipMaterials[i]))
                    _renderers[i].sharedMaterials = _clipRestore[i];
            }

            foreach (Material clone in _clipClones)
                Destroy(clone);
            _clipClones.Clear();
            _clipMaterials = null;
            _clipRestore = null;
        }

        /// <summary>지금 머티리얼 칸마다 _ClipPlane 을 지원하면 복제해 키워드를 켜고 바꿔 끼운다.</summary>
        private void CreateClipMaterials()
        {
            _clipMaterials = new Material[_renderers.Length][];
            _clipRestore = new Material[_renderers.Length][];
            for (int i = 0; i < _renderers.Length; i++)
            {
                Material[] current = _renderers[i].sharedMaterials;
                var replaced = new Material[current.Length];
                for (int slot = 0; slot < current.Length; slot++)
                {
                    Material source = current[slot];
                    if (source == null || !source.HasProperty(ClipPlaneId))
                    {
                        replaced[slot] = source;
                        continue;
                    }

                    var clone = new Material(source) { name = source.name + " (Clip)" };
                    clone.EnableKeyword(PlaneClipKeyword);
                    _clipClones.Add(clone);
                    replaced[slot] = clone;
                }

                _clipRestore[i] = current;
                _clipMaterials[i] = replaced;
                _renderers[i].sharedMaterials = replaced;
            }
        }

        /// <summary>_ClipPlane 을 지원하지 않는 렌더러는 중심(경계 상자)이 지우는 쪽에 있으면 숨긴다.</summary>
        private void UpdatePlaneClip()
        {
            if (_clipMaterials == null)
                return;

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null || UsesKeyword(_clipMaterials[i], PlaneClipKeyword))
                    continue;
                _renderers[i].enabled = Vector3.Dot(_renderers[i].bounds.center - _clipPoint, _clipNormal) <= 0f;
            }
        }

        private static bool SameMaterials(Material[] a, Material[] b)
        {
            if (a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                    return false;
            }

            return true;
        }
    }
}
