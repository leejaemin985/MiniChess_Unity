using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniChess.Client.Interaction
{
    /// <summary>
    /// 배치 중 고른 캐릭터를 옮길 칸까지의 휜 화살표(맞바꾸기면 되돌아오는 화살표도). 칸 위에 떠 있는 곡선을 카메라를 향한 띠로 그린다.
    /// 선의 굵기 안쪽 비율, 빛 번짐, 화살촉 모양은 MiniChess/MoveArrow 셰이더가 정한다.
    /// </summary>
    public class PlacementArrowView : MonoBehaviour
    {
        private const string MaterialPath = "Materials/MoveArrow";
        private const int Segments = 24;

        // 월드 단위(칸 하나 = 약 1). 띠와 화살촉의 폭은 번짐까지 포함한 절반 폭이다.
        private const float HalfWidth = 0.1f;
        private const float HeadHalfSize = 0.18f;
        private const float StartHeight = 0.13f;
        private const float EndHeight = 0.08f;

        /// <summary>얼굴 토큰의 가장자리까지의 거리. 화살표가 얼굴을 가리지 않게 그만큼 떨어져 시작하고, 맞바꿀 때는 그 앞에서 끝난다.</summary>
        private const float TokenRadius = PlacementToken.Diameter * 0.5f;

        /// <summary>빈 칸으로 옮길 때 화살촉이 칸 가운데 점 앞에서 멈추는 거리.</summary>
        private const float DotGap = 0.13f;

        /// <summary>옆으로 휘는 정도(두 칸 사이 거리에 대한 비율).</summary>
        private const float Bend = 0.2f;

        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector4> _uvs = new List<Vector4>();
        private readonly List<int> _triangles = new List<int>();
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private Vector3 _from;
        private Vector3 _to;
        private bool _swap;

        private void Awake()
        {
            _mesh = new Mesh { name = "PlacementArrow" };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = Resources.Load<Material>(MaterialPath);
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            if (_renderer.sharedMaterial == null)
                Debug.LogError($"[PlacementArrowView] Resources/{MaterialPath} 머티리얼이 없어 화살표를 그릴 수 없습니다");
            Hide();
        }

        private void OnDestroy() => Destroy(_mesh);

        /// <summary>from 칸에서 to 칸으로 화살표를 그린다. swap 이면 반대 방향도 함께 그린다.</summary>
        public void Show(Vector3 from, Vector3 to, bool swap)
        {
            _from = from;
            _to = to;
            _swap = swap;
            gameObject.SetActive(_renderer.sharedMaterial != null);
        }

        public void Hide() => gameObject.SetActive(false);

        // 카메라를 돌리는 동안에도 띠가 카메라를 향하게 매 프레임 다시 만든다.
        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (view == null)
                return;

            _vertices.Clear();
            _uvs.Clear();
            _triangles.Clear();
            // 화면에서 위로 휘게 카메라에서 먼 쪽으로 굽힌다. 맞바꾸기의 되돌아오는 화살표는 반대쪽으로 갈라진다.
            Vector3 side = Vector3.Cross(_to - _from, Vector3.up) * Bend;
            if (Vector3.Dot(side, view.transform.forward) < 0f)
                side = -side;
            AddArrow(_from, _to, side, view.transform.position);
            if (_swap)
                AddArrow(_to, _from, -side, view.transform.position);

            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetTriangles(_triangles, 0);
        }

        private void AddArrow(Vector3 from, Vector3 to, Vector3 bendSide, Vector3 eye)
        {
            Vector3 flat = to - from;
            Vector3 start = from + Vector3.up * StartHeight + flat.normalized * TokenRadius;
            Vector3 end = to + Vector3.up * EndHeight - flat.normalized * (_swap ? TokenRadius : DotGap);
            Vector3 bend = (start + end) * 0.5f + Vector3.up * (0.25f + flat.magnitude * 0.12f) + bendSide;

            // 화살촉이 끝에 놓이도록 띠는 그 앞에서 멈춘다.
            float stop = 1f - Mathf.Clamp01(HeadHalfSize * 1.1f / Mathf.Max(0.01f, Vector3.Distance(bend, end) * 2f));
            int first = _vertices.Count;
            for (int i = 0; i <= Segments; i++)
            {
                float along = (float)i / Segments;
                Vector3 point = Point(start, bend, end, along * stop, out Vector3 tangent);
                Vector3 across = Vector3.Cross(point - eye, tangent).normalized * HalfWidth;
                Add(point - across, -1f, along, 0f);
                Add(point + across, 1f, along, 0f);
                if (i < Segments)
                    AddQuad(first + i * 2);
            }

            Vector3 tip = Point(start, bend, end, 1f, out Vector3 direction);
            Vector3 look = (tip - eye).normalized;
            Vector3 right = Vector3.Cross(look, direction).normalized * HeadHalfSize;
            Vector3 forward = Vector3.Cross(right, look).normalized * HeadHalfSize;
            Vector3 center = tip - forward * 0.6f;
            int head = _vertices.Count;
            Add(center - forward - right, -1f, -1f, 1f);
            Add(center - forward + right, 1f, -1f, 1f);
            Add(center + forward - right, -1f, 1f, 1f);
            Add(center + forward + right, 1f, 1f, 1f);
            AddQuad(head);
        }

        private static Vector3 Point(Vector3 start, Vector3 bend, Vector3 end, float t, out Vector3 tangent)
        {
            tangent = (2f * (1f - t) * (bend - start) + 2f * t * (end - bend)).normalized;
            return (1f - t) * (1f - t) * start + 2f * (1f - t) * t * bend + t * t * end;
        }

        /// <summary>띠(part 0)는 x 가 폭, y 가 길이 비율. 화살촉(part 1)은 x, y 가 칸 안 좌표(-1~1, 위가 끝).</summary>
        private void Add(Vector3 world, float x, float y, float part)
        {
            _vertices.Add(transform.InverseTransformPoint(world));
            _uvs.Add(new Vector4(x, y, part, 0f));
        }

        private void AddQuad(int first)
        {
            _triangles.Add(first);
            _triangles.Add(first + 2);
            _triangles.Add(first + 1);
            _triangles.Add(first + 1);
            _triangles.Add(first + 2);
            _triangles.Add(first + 3);
        }
    }
}
