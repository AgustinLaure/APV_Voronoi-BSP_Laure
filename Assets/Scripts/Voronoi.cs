using UnityEngine;
using System.Collections.Generic;
using CustomMath;

public class Voronoi : MonoBehaviour
{
    [SerializeField] private GameObject[] regionsObj;
    [SerializeField] private GameObject player;

    private List<Region> regions = new List<Region>();
    private bool isAllSet = false;
    private Color isPlayerInColor;

    const float epsilon = 1e-06f;

    public class Region
    {
        public Region(Color color, Vec3 pos)
        {
            this.pos = pos;
            this.color = color;
            this.baseColor = color;
        }

        private bool isPlayerIn = false;
        public bool IsPlayerIn { get { return isPlayerIn; } set { isPlayerIn = value; } }

        private Color baseColor;
        public Color BaseColor { get { return baseColor; } private set { } }

        private Color color;
        public Color Color { get { return color; } set { color = value; } }

        public Vec3 pos;
        public List<MyPlane> planes = new List<MyPlane>();
    }

    private void Awake()
    {
        isPlayerInColor.r = 10f;
        isPlayerInColor.g = 10f;
        isPlayerInColor.b = 10f;
        isPlayerInColor.a = 1f;

        SetRegionsPos();
        SetRegionsPlanes();
        isAllSet = true;
    }

    private void Update()
    {
        UpdateClosestRegionToPlayer();

        for (int i = 0; i < regionsObj.Length; i++)
        {
            Color currentColor = regions[i].BaseColor;

            if (regions[i].IsPlayerIn)
            {
                currentColor = isPlayerInColor;
            }

            regions[i].Color = currentColor;

            regionsObj[i].GetComponent<MeshRenderer>().material.color = regions[i].Color;
        }
    }

    private void UpdateClosestRegionToPlayer()
    {
        Region closestRegionToPlayer = GetClosestRegion(new Vec3(player.transform.position));

        foreach (var region in regions)
        {
            region.IsPlayerIn = region == closestRegionToPlayer;
        }
    }
    private void SetRegionsPos()
    {
        for (int i = 0; i < regionsObj.Length; i++)
        {
            regions.Add(new Region(GetRandomColor(), new Vec3(regionsObj[i].transform.position)));
        }
    }

    private Color GetRandomColor()
    {
        Color randomColor;
        randomColor.r = Random.Range(20, 255) / 255f;
        randomColor.g = Random.Range(20, 255) / 255f;
        randomColor.b = Random.Range(20, 255) / 255f;
        randomColor.a = 1f;

        return randomColor;
    }
    private void SetRegionsPlanes()
    {
        for (int i = 0; i < regions.Count; i++)
        {
            for (int j = 0; j < regions.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                regions[i].planes.Add(GetPlaneInBetween(regions[i].pos, regions[j].pos));
            }
        }

        SetLimits();

        RemoveRedundantPlanes();
    }

    private const int maxPlanesBoundingBox = 6;
    private const float limitsDistance = 150f;
    private MyPlane[] limits = new MyPlane[maxPlanesBoundingBox];

    private void SetLimits()
    {
        limits[0] = new MyPlane(Vec3.Left, -limitsDistance);
        limits[1] = new MyPlane(Vec3.Right, -limitsDistance);

        limits[2] = new MyPlane(Vec3.Up, -limitsDistance);
        limits[3] = new MyPlane(Vec3.Down, -limitsDistance);

        limits[4] = new MyPlane(Vec3.Forward, -limitsDistance);
        limits[5] = new MyPlane(Vec3.Back, -limitsDistance);
    }

    private void AddLimits(List<MyPlane> list)
    {
        foreach (MyPlane limit in limits)
        {
            list.Add(limit);
        }
    }

    private void RemoveRedundantPlanes()
    {
        for (int i = 0; i < regions.Count; i++)
        {
            List<MyPlane> currentPlanes = new List<MyPlane>(regions[i].planes);
            AddLimits(currentPlanes);

            int planesCount = currentPlanes.Count;
            bool[] isntRedundant = new bool[planesCount];

            for (int j = 0; j < planesCount - 2; j++)
            {
                for (int k = j + 1; k < planesCount - 1; k++)
                {
                    for (int l = k + 1; l < planesCount; l++)
                    {
                        if (TryGetIntersectionVertex(currentPlanes[j], currentPlanes[k], currentPlanes[l], out Vec3 vertex))
                        {
                            if (IsInsideAllPlanes(vertex, currentPlanes))
                            {
                                isntRedundant[j] = true;
                                isntRedundant[k] = true;
                                isntRedundant[l] = true;
                            }
                        }
                    }
                }
            }

            for (int j = regions[i].planes.Count - 1; j >= 0; j--)
            {
                if (!isntRedundant[j])
                {
                    regions[i].planes.RemoveAt(j);
                }
            }
        }
    }

    private bool TryGetIntersectionVertex(MyPlane a, MyPlane b, MyPlane c, out Vec3 vertex)
    {
        vertex = Vec3.Zero;

        Vector4 column1 = new Vector4(
            a.Normal.x,
            b.Normal.x,
            c.Normal.x,
            0f
            );
        Vector4 column2 = new Vector4(
            a.Normal.y,
            b.Normal.y,
            c.Normal.y,
            0f
            );
        Vector4 column3 = new Vector4(
            a.Normal.z,
            b.Normal.z,
            c.Normal.z,
            0f
            );
        Vector4 column4 = new Vector4(
            0f,
            0f,
            0f,
            1f
            );

        Mat4x4 normals = new Mat4x4(column1, column2, column3, column4);

        if (Mathf.Abs(normals.determinant) < epsilon)
        {
            return false;
        }

        Vector4 finalPosition = new Vector4(0f, 0f, 0f, 1f);
        Vector4 distances = new Vector4(a.Distance, b.Distance, c.Distance, 1f);

        finalPosition = normals.inverse * distances;

        vertex = new Vec3(finalPosition.x, finalPosition.y, finalPosition.z);

        return true;
    }

    private bool IsInsideAllPlanes(Vec3 vertex, List<MyPlane> planes)
    {
        foreach (MyPlane currentPlane in planes)
        {
            if (currentPlane.GetDistanceToPoint(vertex) < -MyPlane.epsilon)
            {
                return false;
            }
        }

        return true;
    }

    private MyPlane GetPlaneInBetween(Vec3 from, Vec3 to)
    {
        Vec3 middlePoint = from + (to - from) / 2;
        Vec3 planeNormal = from - middlePoint;

        return new MyPlane(planeNormal, middlePoint);
    }

    private void DrawPlaneFromRegion(MyPlane plane, Vec3 regionPos, Color color)
    {
        Vec3 planeCenter = plane.ClosestPointOnPlane(regionPos);
        Gizmos.color = color;

        Gizmos.DrawLine(planeCenter, planeCenter + plane.Normal);

        //draw tip
        Gizmos.DrawSphere(planeCenter + plane.Normal, 0.05f);

        Gizmos.color = default;
    }

    public Region GetClosestRegion(Vec3 point)
    {
        for (int i = 0; i < regions.Count; i++)
        {
            if (IsInRegion(regions[i], point))
            {
                return regions[i];
            }
        }
        return regions[0];
    }

    private bool IsInRegion(Region region, Vec3 point)
    {
        bool isInRegion = true;

        for (int i = 0; i < region.planes.Count; i++)
        {
            if (!region.planes[i].GetSide(point))
            {
                isInRegion = false;
            }
        }

        return isInRegion;
    }
    private void OnDrawGizmos()
    {
        if (!isAllSet)
        {
            return;
        }

        for (int i = 0; i < regions.Count; i++)
        {
            for (int j = 0; j < regions[i].planes.Count; j++)
            {
                DrawPlaneFromRegion(regions[i].planes[j], regions[i].pos, regions[i].Color);
            }
        }
    }
}
