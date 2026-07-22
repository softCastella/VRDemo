using UnityEngine;

namespace FireSafetyVR
{
    /// <summary>
    /// NozzleStartPoint ~ NozzleEndPoint 사이를 프로시저럴 원통(Tube) 메시로 렌더링.
    /// updateEveryFrame = false(기본)이면 Start에서 1회만 생성해 정적 메시로 유지.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class TubeFireHose : MonoBehaviour
    {
        [Header("연결 대상")]
        [Tooltip("호스가 시작되는 위치 (소화기 몸통 연결부)")]
        [SerializeField] private Transform hoseStart;

        [Tooltip("호스 끝이 따라갈 노즐/손잡이")]
        [SerializeField] private Transform nozzle;

        [Header("튜브 형태")]
        [Tooltip("곡선 분할 수 (많을수록 부드러움, VR 권장: 12~20)")]
        [SerializeField] private int segmentCount = 16;

        [Tooltip("원 단면 분할 수 (많을수록 둥글게, 권장: 8~12)")]
        [SerializeField] private int radialSegments = 8;

        [Tooltip("튜브 반지름 (m)")]
        [SerializeField] private float radius = 0.02f;

        [Tooltip("호스가 아래로 처지는 정도 (m)")]
        [SerializeField] private float sagAmount = 0.1f;

        [Header("캡 처리")]
        [Tooltip("양 끝단을 원형 캡으로 막을지 여부")]
        [SerializeField] private bool addEndCaps = true;

        [Header("연결 처리")]
        [Tooltip("끝점에서 노즐/몸통 메시 안으로 파고들 거리 (m). 틈 제거용")]
        [SerializeField] private float endExtension = 0.015f;

        [Tooltip("true: 매 프레임 메시 갱신 (노즐이 움직일 때). false: Start에서 1회만 생성 (정적)")]
        [SerializeField] private bool updateEveryFrame = false;

        private MeshFilter meshFilter;
        private Mesh mesh;

        private void Awake()
        {
            meshFilter = GetComponent<MeshFilter>();
            mesh = new Mesh { name = "TubeHose" };
            meshFilter.mesh = mesh;
        }

        private void OnEnable()
        {
            if (hoseStart == null || nozzle == null) return;
            BuildMesh();
        }

        private void LateUpdate()
        {
            if (!updateEveryFrame) return;
            if (hoseStart == null || nozzle == null) return;
            BuildMesh();
        }

        [ContextMenu("Rebuild Mesh")]
        public void RebuildMesh()
        {
            if (mesh == null)
            {
                meshFilter = GetComponent<MeshFilter>();
                mesh = new Mesh { name = "TubeHose" };
                meshFilter.mesh = mesh;
            }
            if (hoseStart != null && nozzle != null)
                BuildMesh();
        }

        private void BuildMesh()
        {
            int seg = Mathf.Max(2, segmentCount);
            int rad = Mathf.Max(3, radialSegments);

            // ── 1. 큐빅 베지어 곡선 포인트 계산 (world space) ──────────────
            // 양 끝점에서 자연스럽게 접근하도록 제어점 배치
            Vector3[] curve = new Vector3[seg];
            Vector3 startRaw = hoseStart.position;
            Vector3 endRaw   = nozzle.position;

            // endExtension: 튜브를 노즐/몸통 메시 안으로 살짝 파고들게 해 틈 제거
            Vector3 axis = (endRaw - startRaw).normalized;
            Vector3 start = startRaw - axis * endExtension;
            Vector3 end   = endRaw   + axis * endExtension;

            float dist = Vector3.Distance(start, end);
            float tension = Mathf.Clamp(dist * 0.45f, 0.05f, 0.6f);

            // 제어점: 시작/끝점에서 수평 방향으로 뻗고 중간에서 아래로 처짐
            Vector3 mid = (start + end) * 0.5f;
            Vector3 p1 = start + (mid - start).normalized * tension + Vector3.down * sagAmount;
            Vector3 p2 = end   + (mid - end).normalized   * tension + Vector3.down * sagAmount;

            for (int i = 0; i < seg; i++)
            {
                float t = (float)i / (seg - 1);
                curve[i] = CubicBezier(start, p1, p2, end, t);
            }

            // ── 2. Parallel-Transport 프레임 계산 (트위스트 방지) ──────────
            Vector3[] forwards = new Vector3[seg];
            Vector3[] rights   = new Vector3[seg];
            Vector3[] ups      = new Vector3[seg];

            forwards[0] = (curve[1] - curve[0]).normalized;
            if (forwards[0] == Vector3.zero) forwards[0] = Vector3.forward;

            // 초기 right: forward와 수직인 안정된 벡터
            Vector3 initRight = Vector3.Cross(forwards[0], Vector3.up);
            if (initRight.sqrMagnitude < 0.001f)
                initRight = Vector3.Cross(forwards[0], Vector3.right);
            rights[0] = initRight.normalized;
            ups[0]    = Vector3.Cross(rights[0], forwards[0]).normalized;

            for (int i = 1; i < seg; i++)
            {
                if (i < seg - 1)
                    forwards[i] = (curve[i + 1] - curve[i]).normalized;
                else
                    forwards[i] = forwards[i - 1];

                if (forwards[i] == Vector3.zero) forwards[i] = forwards[i - 1];

                // 이전 right를 새 forward와 수직이 되도록 투영
                rights[i] = Vector3.ProjectOnPlane(rights[i - 1], forwards[i]).normalized;
                if (rights[i] == Vector3.zero) rights[i] = rights[i - 1];
                ups[i] = Vector3.Cross(rights[i], forwards[i]).normalized;
            }

            // ── 3. 정점 생성 ──────────────────────────────────────────────
            int ringVerts  = rad + 1;
            int bodyVerts  = seg * ringVerts;
            int capVerts   = addEndCaps ? (rad + 1) * 2 : 0; // 각 캡: 중심(1) + rad개
            int totalVerts = bodyVerts + capVerts;

            Vector3[] verts = new Vector3[totalVerts];
            Vector2[] uvs   = new Vector2[totalVerts];

            // 로컬 좌표로 변환
            for (int s = 0; s < seg; s++)
            {
                Vector3 center = transform.InverseTransformPoint(curve[s]);
                Vector3 r      = transform.InverseTransformDirection(rights[s]);
                Vector3 u      = transform.InverseTransformDirection(ups[s]);

                for (int rv = 0; rv <= rad; rv++)
                {
                    float angle  = (float)rv / rad * Mathf.PI * 2f;
                    Vector3 offset = (r * Mathf.Cos(angle) + u * Mathf.Sin(angle)) * radius;
                    int vi = s * ringVerts + rv;
                    verts[vi] = center + offset;
                    uvs[vi]   = new Vector2((float)rv / rad, (float)s / (seg - 1));
                }
            }

            // 캡 정점 (중심 + 가장자리 링 공유)
            if (addEndCaps)
            {
                int capBase = bodyVerts;

                // 시작 캡
                Vector3 startCenter = transform.InverseTransformPoint(curve[0]);
                verts[capBase] = startCenter;
                uvs[capBase]   = new Vector2(0.5f, 0f);
                for (int rv = 0; rv < rad; rv++)
                {
                    float angle  = (float)rv / rad * Mathf.PI * 2f;
                    Vector3 r    = transform.InverseTransformDirection(rights[0]);
                    Vector3 u    = transform.InverseTransformDirection(ups[0]);
                    Vector3 offset = (r * Mathf.Cos(angle) + u * Mathf.Sin(angle)) * radius;
                    verts[capBase + 1 + rv] = startCenter + offset;
                    uvs[capBase + 1 + rv]   = new Vector2(0.5f + Mathf.Cos(angle) * 0.5f, 0.5f + Mathf.Sin(angle) * 0.5f);
                }

                // 끝 캡
                int endCapBase = capBase + rad + 1;
                Vector3 endCenter = transform.InverseTransformPoint(curve[seg - 1]);
                verts[endCapBase] = endCenter;
                uvs[endCapBase]   = new Vector2(0.5f, 1f);
                for (int rv = 0; rv < rad; rv++)
                {
                    float angle  = (float)rv / rad * Mathf.PI * 2f;
                    Vector3 r    = transform.InverseTransformDirection(rights[seg - 1]);
                    Vector3 u    = transform.InverseTransformDirection(ups[seg - 1]);
                    Vector3 offset = (r * Mathf.Cos(angle) + u * Mathf.Sin(angle)) * radius;
                    verts[endCapBase + 1 + rv] = endCenter + offset;
                    uvs[endCapBase + 1 + rv]   = new Vector2(0.5f + Mathf.Cos(angle) * 0.5f, 0.5f + Mathf.Sin(angle) * 0.5f);
                }
            }

            // ── 4. 트라이앵글 생성 ──────────────────────────────────────────
            int bodyTris = (seg - 1) * rad * 6;
            int capTris  = addEndCaps ? rad * 3 * 2 : 0;
            int[] tris   = new int[bodyTris + capTris];
            int ti = 0;

            // 튜브 몸통
            for (int s = 0; s < seg - 1; s++)
            {
                for (int rv = 0; rv < rad; rv++)
                {
                    int a = s * ringVerts + rv;
                    int b = s * ringVerts + rv + 1;
                    int c = (s + 1) * ringVerts + rv;
                    int d = (s + 1) * ringVerts + rv + 1;

                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            // 시작 캡 (법선 방향 반전: 안쪽을 보게)
            if (addEndCaps)
            {
                int capBase = bodyVerts;
                for (int rv = 0; rv < rad; rv++)
                {
                    int next = (rv + 1) % rad;
                    tris[ti++] = capBase;
                    tris[ti++] = capBase + 1 + next;
                    tris[ti++] = capBase + 1 + rv;
                }

                // 끝 캡
                int endCapBase = capBase + rad + 1;
                for (int rv = 0; rv < rad; rv++)
                {
                    int next = (rv + 1) % rad;
                    tris[ti++] = endCapBase;
                    tris[ti++] = endCapBase + 1 + rv;
                    tris[ti++] = endCapBase + 1 + next;
                }
            }

            // ── 5. 메시 적용 ────────────────────────────────────────────────
            mesh.Clear();
            mesh.vertices  = verts;
            mesh.uv        = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        private static Vector3 CubicBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u  = 1f - t;
            float u2 = u * u;
            float u3 = u2 * u;
            float t2 = t * t;
            float t3 = t2 * t;
            return u3 * p0 + 3f * u2 * t * p1 + 3f * u * t2 * p2 + t3 * p3;
        }

        private void OnDrawGizmosSelected()
        {
            if (hoseStart == null || nozzle == null) return;

            Vector3 start = hoseStart.position;
            Vector3 end   = nozzle.position;
            float dist    = Vector3.Distance(start, end);
            float tension = Mathf.Clamp(dist * 0.45f, 0.05f, 0.6f);
            Vector3 mid   = (start + end) * 0.5f;
            Vector3 p1    = start + (mid - start).normalized * tension + Vector3.down * sagAmount;
            Vector3 p2    = end   + (mid - end).normalized   * tension + Vector3.down * sagAmount;

            Gizmos.color = Color.cyan;
            Gizmos.DrawSphere(start, 0.03f);
            Gizmos.DrawSphere(end, 0.03f);

            Gizmos.color = Color.yellow;
            Vector3 prev = start;
            for (int i = 1; i <= 20; i++)
            {
                Vector3 next = CubicBezier(start, p1, p2, end, i / 20f);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }
    }
}
