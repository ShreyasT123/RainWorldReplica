
using UnityEngine;
using System.Collections.Generic;

namespace RainWorldReplica
{
    public class PrototypeRoom : MonoBehaviour
    {
        public float width = 24f;
        public float groundY = 0f;
        public float terrainDepth = 8f;
        public int resolution = 48;

        public Color groundColor = new Color(0.28f, 0.25f, 0.23f);

        public void Generate(float startX, int roomIndex)
        {
            transform.position = Vector3.zero;

            List<Vector2> points = new List<Vector2>();

            for (int i = 0; i <= resolution; i++)
            {
                float t = i / (float)resolution;
                float x = startX + t * width;

                float slope = roomIndex == 0
                    ? Mathf.Sin(t * Mathf.PI * 2f) * 2f
                    : Mathf.Sin(t * Mathf.PI * 3f) * 2.5f;

                float y = groundY + slope;

                points.Add(new Vector2(x, y));
            }

            // Collision along the terrain surface.
            EdgeCollider2D edge = gameObject.AddComponent<EdgeCollider2D>();
            edge.points = points.ToArray();

            // Close the terrain at the bottom for rendering.
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();

            float bottom = groundY - terrainDepth;

            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[i + 1];

                int index = vertices.Count;

                vertices.Add(new Vector3(a.x, bottom, 0));
                vertices.Add(new Vector3(b.x, bottom, 0));
                vertices.Add(new Vector3(b.x, b.y, 0));
                vertices.Add(new Vector3(a.x, a.y, 0));

                triangles.Add(index);
                triangles.Add(index + 1);
                triangles.Add(index + 2);

                triangles.Add(index);
                triangles.Add(index + 2);
                triangles.Add(index + 3);
            }

            Mesh mesh = new Mesh();
            mesh.name = "ProceduralRoomTerrain";
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();

            GameObject visual = new GameObject("TerrainVisual");
            visual.transform.SetParent(transform, false);

            MeshFilter filter = visual.AddComponent<MeshFilter>();
            MeshRenderer renderer = visual.AddComponent<MeshRenderer>();

            filter.sharedMesh = mesh;
            renderer.material = new Material(Shader.Find("Sprites/Default"));
            renderer.material.color = groundColor;
        }
    }
}
