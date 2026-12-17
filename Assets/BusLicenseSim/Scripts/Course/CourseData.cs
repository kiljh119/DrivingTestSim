using System.Collections.Generic;
using UnityEngine;

namespace BusSim
{
    public enum LineKind { Detection, Confirm, Center, Edge, Stop, Paint }

    /// <summary>노면 선. Detection = 검지선(황색 실선, 바퀴 접촉 시 감점), Confirm = 확인선.</summary>
    public class LineFeature
    {
        public List<Vector2> Pts;
        public float Width;
        public LineKind Kind;
        public string Owner;
        public Rect Bounds;
        public bool Touching;
        public float Cooldown;

        public LineFeature(List<Vector2> pts, float width, LineKind kind, string owner)
        {
            Pts = pts; Width = width; Kind = kind; Owner = owner;
            Bounds = Geo.Bounds(pts);
        }

        public float Dist(Vector2 p) { return Geo.DistToPolyline(p, Pts, false); }
    }

    /// <summary>주행 가능한 포장 영역.</summary>
    public class Area
    {
        public List<Vector2> Poly;
        public Rect Bounds;
        public Area(List<Vector2> poly) { Poly = Geo.RemoveDuplicates(poly, true); Bounds = Geo.Bounds(Poly); }
        public bool Contains(Vector2 p)
        {
            return Geo.InRect(Bounds, p, 0f) && Geo.PointInPolygon(p, Poly);
        }
    }

    /// <summary>경사로: 오르막(%) → 정상부 → 내리막(%) 높이 단면.</summary>
    public class HillRegion
    {
        public Frame F;
        public float XMin, XMax;
        public float Up, Top, Down, Height;

        public float S(Vector2 p) { return F.S(p); }

        public float HeightAt(Vector2 p)
        {
            float x = F.X(p);
            if (x < XMin - 0.05f || x > XMax + 0.05f) return 0f;
            float s = F.S(p);
            if (s <= 0f) return 0f;
            if (s < Up) return Height * s / Up;
            if (s < Up + Top) return Height;
            if (s < Up + Top + Down) return Height * (1f - (s - Up - Top) / Down);
            return 0f;
        }
    }

    /// <summary>통과 판정선. Fwd 방향으로 넘어가면 통과.</summary>
    public class Gate
    {
        public Vector2 A, B, Fwd;
        public Gate(Frame f, float y, float x0, float x1)
        {
            A = f.W(x0, y); B = f.W(x1, y); Fwd = f.F;
        }
        public Vector2 C { get { return (A + B) * 0.5f; } }
        public float Side(Vector2 p) { return Vector2.Dot(p - C, Fwd); }
        public bool Crossed(Vector2 prev, Vector2 now)
        {
            if (!(Side(prev) < 0f && Side(now) >= 0f)) return false;
            Vector2 along = B - A;
            float half = along.magnitude * 0.5f;
            along.Normalize();
            return Mathf.Abs(Vector2.Dot(now - C, along)) <= half + 2.5f;
        }
    }

    public struct PoleObstacle
    {
        public Vector2 P;
        public float R;
        public string Name;
    }

    public struct WallObstacle
    {
        public Vector2 A, B;
        public float R;
        public string Name;
    }

    public class CourseData
    {
        /// <summary>바퀴 자국 무늬(장내 코스). 이 코스를 달릴 때 셰이더 전역 값으로 건다.</summary>
        public Texture2D WearTex; public Vector4 WearRect = new Vector4(0, 0, 1e-4f, 1e-4f);
        public void ApplyWear() { Shader.SetGlobalTexture("_BusWear", WearTex != null ? WearTex : Texture2D.blackTexture); Shader.SetGlobalVector("_BusWearRect", WearRect); }
        public LicenseKind License = LicenseKind.Class1Large;
        public readonly List<LineFeature> Lines = new List<LineFeature>();
        public Area Pavement;                                        // 시험장 전체 포장면 외곽
        public readonly List<Area> Islands = new List<Area>();       // 연석으로 둘러싸인 녹지(들어가면 차로 이탈)
        public readonly List<PoleObstacle> Poles = new List<PoleObstacle>(); // 기둥·나무 등 원형 구조물
        public readonly List<WallObstacle> Walls = new List<WallObstacle>(); // 가드레일·방호벽·건물 벽 등 선형 구조물
        public float CurbHeight = 0.15f;
        public List<Vector2> SPath;                                  // 곡선코스 중심선
        public TrafficLight Signal;
        public EmergencyTask Emergency;
        public readonly List<HillRegion> Hills = new List<HillRegion>();
        public readonly List<ExamTask> Tasks = new List<ExamTask>();
        public readonly List<RouteLeg> Legs = new List<RouteLeg>(); // 길 안내용 경로
        public Pose StartPose;
        public float RouteLength;
        public Vector3 Center;
        public float Extent;

        public void AddPole(Vector2 p, float r, string name)
        {
            Poles.Add(new PoleObstacle { P = p, R = r, Name = name });
        }

        public void AddWall(Vector2 a, Vector2 b, float r, string name)
        {
            Walls.Add(new WallObstacle { A = a, B = b, R = r, Name = name });
        }

        public void AddBoxWalls(Vector2 center, float sizeX, float sizeZ, string name)
        {
            float hx = sizeX * 0.5f, hz = sizeZ * 0.5f;
            Vector2 p0 = center + new Vector2(-hx, -hz), p1 = center + new Vector2(hx, -hz);
            Vector2 p2 = center + new Vector2(hx, hz), p3 = center + new Vector2(-hx, hz);
            AddWall(p0, p1, 0.12f, name); AddWall(p1, p2, 0.12f, name);
            AddWall(p2, p3, 0.12f, name); AddWall(p3, p0, 0.12f, name);
        }

        public virtual float Height(Vector2 p)
        {
            float h = 0f;
            for (int i = 0; i < Hills.Count; i++)
            {
                float v = Hills[i].HeightAt(p);
                if (v > h) h = v;
            }
            return h;
        }

        /// <summary>바퀴 위치가 연석 위(녹지 섬 내부 또는 외곽 포장면 바깥)인지 판정하고 연석 가장자리 정보를 돌려준다.</summary>
        public virtual bool CheckCurb(Vector2 p, out float depthOnCurb, out Vector2 edgePt)
        {
            Vector2 c;
            if (Pavement != null && !Pavement.Contains(p))
            {
                depthOnCurb = Geo.DistToPolyline(p, Pavement.Poly, true, out edgePt);
                return true;
            }
            for (int i = 0; i < Islands.Count; i++)
            {
                if (Islands[i].Contains(p))
                {
                    depthOnCurb = Geo.DistToPolyline(p, Islands[i].Poly, true, out c);
                    edgePt = c;
                    return true;
                }
            }
            depthOnCurb = 0f;
            edgePt = p;
            return false;
        }

        /// <summary>바퀴 지면 높이(경사로 + 연석 15cm 단차).</summary>
        public float WheelHeight(Vector2 p)
        {
            float baseH = Height(p);
            float depth; Vector2 edge;
            if (CheckCurb(p, out depth, out edge))
                return baseH + CurbHeight * Mathf.Clamp01(0.35f + depth / 0.12f);
            return baseH;
        }

        /// <summary>차체 직사각형과 구조물(기둥·가드레일·방호벽·부스·건물) 충돌 해결.</summary>
        public virtual bool ResolveStructureCollision(Vector2 boxC, Vector2 boxR, Vector2 boxF, float hx, float hz, out Vector2 totalPush, out string hitName)
        {
            totalPush = Vector2.zero;
            hitName = null;
            bool any = false;
            for (int i = 0; i < Poles.Count; i++)
            {
                Vector2 push;
                if (Geo.OverlapBoxCircle(boxC + totalPush, boxR, boxF, hx, hz, Poles[i].P, Poles[i].R, out push))
                {
                    totalPush += push;
                    if (hitName == null) hitName = Poles[i].Name;
                    any = true;
                }
            }
            for (int i = 0; i < Walls.Count; i++)
            {
                Vector2 push;
                if (Geo.OverlapBoxSegment(boxC + totalPush, boxR, boxF, hx, hz, Walls[i].A, Walls[i].B, Walls[i].R, out push))
                {
                    totalPush += push;
                    if (hitName == null) hitName = Walls[i].Name;
                    any = true;
                }
            }
            return any;
        }

        /// <summary>바퀴 중심이 포장면 안쪽인지. margin 만큼은 연석에 걸쳐도 허용.</summary>
        public virtual bool OnRoad(Vector2 p, float margin)
        {
            if (!Pavement.Contains(p) && Geo.DistToPolyline(p, Pavement.Poly, true) > margin) return false;
            for (int i = 0; i < Islands.Count; i++)
                if (Islands[i].Contains(p) && Geo.DistToPolyline(p, Islands[i].Poly, true) > margin) return false;
            return true;
        }
    }
}