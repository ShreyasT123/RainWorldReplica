
using UnityEngine;

namespace RainWorldReplica
{
    public class PrototypeGameManager : MonoBehaviour
    {
        private const float RoomWidth = 24f;

        private Camera mainCamera;
        private Transform player;

        private void Start()
        {
            CreateCamera();

            CreateRoom(0, 0f);
            CreateRoom(1, RoomWidth);

            CreatePlayer();

            mainCamera.transform.position =
                new Vector3(12f, 6f, -10f);
        }

        private void CreateRoom(int index, float startX)
        {
            GameObject roomObject =
                new GameObject("Room_" + index);

            PrototypeRoom room =
                roomObject.AddComponent<PrototypeRoom>();

            room.width = RoomWidth;
            room.resolution = 48;

            room.Generate(startX, index);
        }

        private void CreatePlayer()
        {
            GameObject obj = new GameObject("CirclePlayer");

            obj.transform.position = new Vector3(4f, 5f, 0f);

            SpriteRenderer sprite =
                obj.AddComponent<SpriteRenderer>();

            sprite.sprite = CreateCircleSprite();
            sprite.color = new Color(0.9f, 0.9f, 0.85f);

            obj.transform.localScale =
                new Vector3(1.2f, 1.2f, 1f);

            CircleCollider2D collider =
                obj.AddComponent<CircleCollider2D>();

            collider.radius = 0.5f;

            Rigidbody2D rb =
                obj.AddComponent<Rigidbody2D>();

            rb.mass = 1f;

            obj.AddComponent<CirclePlayerController>();

            player = obj.transform;
        }

        private Sprite CreateCircleSprite()
        {
            const int size = 64;

            Texture2D texture = new Texture2D(
                size, size, TextureFormat.RGBA32, false
            );

            texture.filterMode = FilterMode.Bilinear;

            Vector2 center = new Vector2(size / 2f, size / 2f);
            float radius = size * 0.46f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(
                        new Vector2(x + 0.5f, y + 0.5f),
                        center
                    );

                    float alpha = Mathf.Clamp01(
                        radius - distance + 1f
                    );

                    texture.SetPixel(
                        x, y,
                        new Color(1f, 1f, 1f, alpha)
                    );
                }
            }

            texture.Apply();

            return Sprite.Create(
                texture,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                size
            );
        }

        private void CreateCamera()
        {
            mainCamera = Camera.main;

            if (mainCamera == null)
            {
                GameObject cameraObject =
                    new GameObject("Main Camera");

                cameraObject.tag = "MainCamera";
                mainCamera = cameraObject.AddComponent<Camera>();
            }

            mainCamera.orthographic = true;
            mainCamera.orthographicSize = 8f;
            mainCamera.backgroundColor =
                new Color(0.055f, 0.07f, 0.09f);
        }

        private void LateUpdate()
        {
            if (player == null) return;

            Vector3 target = new Vector3(
                player.position.x,
                player.position.y + 3f,
                -10f
            );

            mainCamera.transform.position = Vector3.Lerp(
                mainCamera.transform.position,
                target,
                1f - Mathf.Exp(-5f * Time.deltaTime)
            );
        }
    }
}
