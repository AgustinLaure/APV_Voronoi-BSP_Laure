using UnityEngine;
using System.Collections.Generic;
using CustomMath;
using Unity.Jobs;
using System;

public class RenderOptimization : MonoBehaviour
{
    public const float epsilon = 1E-05f;

    [SerializeField] private Camera camera;
    [SerializeField] private Building building;
    private List<Window> windows = new List<Window>();
    private List<Vec3> debugPartitions = new List<Vec3>();

    [SerializeField] private float horizontalFov;
    [SerializeField] private float verticalFov;

    private const int precisionX = 5;
    private const int precisionY = 5;

    [SerializeField] private float rayDistance = 1f;
    private Vec3[] raysDir = new Vec3[precisionX * precisionY];
    private Vec3[] raysCollisionPoint = new Vec3[precisionX * precisionY];

    private const int maxFrustumPlanes = 6;
    private MyPlane[] frustum = new MyPlane[maxFrustumPlanes];
    private float cameraAspect;

    void Start()
    {
        SetFrustum();
        SetWindowsRef();
        CalculateRays();
    }

    private void SetWindowsRef()
    {
        for (int i = 0; i < building.rooms.Length; i++)
        {
            for (int j = 0; j < building.rooms[i].windows.Count; j++)
            {
                windows.Add(building.rooms[i].windows[j]);
            }
        }
    }

    private void SetFrustum()
    {
        Vec3 camPos = new Vec3(camera.transform.position);
        Vec3 forward = new Vec3(camera.transform.forward);
        Vec3 right = new Vec3(camera.transform.right);
        Vec3 up = new Vec3(camera.transform.up);

        Vec3 nearCenter = camPos + forward * camera.nearClipPlane;
        Vec3 farCenter = camPos + forward * camera.farClipPlane;

        frustum[0] = new MyPlane(forward, nearCenter);
        frustum[1] = new MyPlane(-forward, farCenter);

        float halfH = Mathf.Tan(horizontalFov * 0.5f * Mathf.Deg2Rad);
        float halfV = Mathf.Tan(verticalFov * 0.5f * Mathf.Deg2Rad);

        cameraAspect = halfH / halfV;

        float farHalfWidth = halfH * camera.farClipPlane;
        float farHalfHeight = halfV * camera.farClipPlane;

        frustum[2] = new MyPlane(right + forward * halfH, camPos);
        frustum[3] = new MyPlane(-right + forward * halfH, camPos);
        frustum[4] = new MyPlane(-up + forward * halfV, camPos);
        frustum[5] = new MyPlane(up + forward * halfV, camPos);
    }

    private void SetDrawableRooms()
    {
        building.ResetIsDrawable();
        debugPartitions.Clear();

        Vec3 firstFrom = new Vec3(camera.transform.position);
        int startingRoomIndex = 0;

        if (building.GetRoomIndex(ref startingRoomIndex, firstFrom))
        {
            building.rooms[startingRoomIndex].isDrawable = true;
        }

        for (int i = 0; i < raysCollisionPoint.Length; i++)
        {
            Vec3 firstTo = raysCollisionPoint[i];

            if (building.GetRoomIndex(ref startingRoomIndex, firstTo))
            {
                building.rooms[startingRoomIndex].isDrawable = true;
            }

            if (!building.AreAtContiguousRooms(firstFrom, firstTo))
            {
                Bsp(firstFrom, firstFrom, firstTo, i);
            }
        }
    }

    private void Bsp(Vec3 current, Vec3 from, Vec3 to, int rayIndex)
    {
        debugPartitions.Add(current);

        int currentRoomIndex = 0;
        building.GetRoomIndex(ref currentRoomIndex, current);

        building.rooms[currentRoomIndex].isDrawable = true;

        Vec3 nextPartitionDir = Vec3.Zero;

        if (building.AreAtContiguousRooms(current, from) && building.AreAtContiguousRooms(current, to))
        {
            return;
        }
        else if (building.AreAtContiguousRooms(current, from))
        {
            nextPartitionDir = to - current;
            from = current;
        }
        else if (building.AreAtContiguousRooms(current, to))
        {
            nextPartitionDir = from - current;
            to = current;
        }

        Vec3 point = current + nextPartitionDir * 0.5f;
        current = point;

        Bsp(current, from, to, rayIndex);
    }
    private bool SetRayCollisionPoint(MyPlane plane, Vec3 dir, int rayIndex, ref float smallestTValue)
    {
        float alignment = Vec3.Dot(plane.Normal, dir);

        if (alignment < epsilon && alignment > -epsilon)
        {
            return false;
        }

        Vec3 cameraPos = new Vec3(camera.transform.position);

        float ortDist = Vec3.Dot(plane.ClosestPointOnPlane(cameraPos) - cameraPos, plane.Normal);

        float t = ortDist / alignment;

        if (t <= epsilon)
        {
            return false;
        }

        Vec3 newCollisionPoint = new Vec3(camera.transform.position) + (dir * t);

        if (IsCollisionPointAtWindow(newCollisionPoint))
        {
            return false;
        }

        if (t < smallestTValue)
        {
            smallestTValue = t;
            raysCollisionPoint[rayIndex] = newCollisionPoint;
        }

        return true;
    }

    private bool IsCollisionPointAtWindow(Vec3 collisionPoint)
    {
        foreach (Window window in windows)
        {
            if (window.IsInsideWindow(collisionPoint))
            {
                return true;
            }
        }

        return false;
    }

    public void CalculateRays()
    {
        CalculateRaysDir();
        CalculateRaysEnd();
        SetDrawableRooms();

        SetFrustum();
        SetDrawableFromFrustum();
    }

    private void SetDrawableFromFrustum()
    {
        foreach (Room room in building.rooms)
        {
            if (!room.isDrawable)
            {
                foreach (GameObject item in room.items)
                {
                    item.SetActive(false);
                }
            }
            else
            {
                foreach (GameObject item in room.items)
                {
                    MeshFilter itemRenderer = item.GetComponent<MeshFilter>();

                    Vector3[] vertices = itemRenderer.sharedMesh.vertices;
                    bool shouldDraw = false;

                    for (int i = 0; i < vertices.Length; i++)
                    {
                        Vector3 vertex = itemRenderer.gameObject.transform.TransformPoint(vertices[i]);

                        if (IsInsideFrustum(new Vec3(vertex.x, vertex.y, vertex.z)))
                        {
                            shouldDraw = true;
                            break;
                        }
                    }

                    itemRenderer.gameObject.SetActive(shouldDraw);
                }
            }
        }
    }

    private bool IsInsideFrustum(Vec3 vertex)
    {
        foreach (MyPlane plane in frustum)
        {
            if (!plane.GetSide(vertex))
            {
                return false;
            }
        }

        return true;
    }

    private void CalculateRaysDir()
    {
        float wideness = Mathf.Tan(horizontalFov * Mathf.Deg2Rad * 0.5f);
        float height = Mathf.Tan(verticalFov * Mathf.Deg2Rad * 0.5f);

        Vec3 bottomLeft = new Vec3(camera.transform.position + camera.transform.forward + -camera.transform.right * wideness + -camera.transform.up * height);

        float wideIter = wideness * 2 / precisionX;
        float heightIter = height * 2 / precisionY;

        int rays = 0;
        for (int i = 0; i < precisionX; i++)
        {
            for (int j = 0; j < precisionY; j++)
            {
                Vec3 vec = new Vec3(bottomLeft + camera.transform.right * wideIter * i + camera.transform.up * heightIter * j);
                vec -= new Vec3(camera.transform.position);
                vec.Normalize();

                raysDir[rays] = vec;
                rays++;
            }
        }
    }
    private void CalculateRaysEnd()
    {
        for (int i = 0; i < raysDir.Length; i++)
        {
            float smallestTValue = float.MaxValue;

            for (int j = 0; j < building.rooms.Length; j++)
            {
                for (int k = 0; k < building.rooms[j].planes.Length; k++)
                {
                    SetRayCollisionPoint(building.rooms[j].planes[k], raysDir[i], i, ref smallestTValue);
                }
            }
        }
    }

    private void DrawRays()
    {
        for (int i = 0; i < raysDir.Length; i++)
        {
            Gizmos.DrawLine(camera.transform.position, raysCollisionPoint[i]);
        }

        for (int i = 0; i < raysCollisionPoint.Length; i++)
        {
            Gizmos.DrawSphere(raysCollisionPoint[i], 0.05f);
        }

        foreach (Vec3 partition in debugPartitions)
        {
            Gizmos.DrawSphere(partition, 0.05f);
        }
    }

    public void OnDrawGizmos()
    {
        DrawRays();

        //Gizmos.matrix = Matrix4x4.TRS(camera.transform.position, camera.transform.rotation, Vector3.one);
        //
        //Gizmos.DrawFrustum(Vector3.zero, verticalFov, camera.farClipPlane, camera.nearClipPlane, cameraAspect);
        //
        //Gizmos.matrix = Matrix4x4.identity;
    }
}
