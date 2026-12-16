
using UnityEngine;

namespace RainWorldReplica
{
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    public class CirclePlayerController : MonoBehaviour
    {
        public float moveSpeed = 8f;
        public float jumpForce = 9f;

        private Rigidbody2D body;
        private bool grounded;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();

            body.gravityScale = 3f;
            body.freezeRotation = true;
            body.collisionDetectionMode =
                CollisionDetectionMode2D.Continuous;
        }

        private void Update()
        {
            if (grounded && Input.GetKeyDown(KeyCode.Space))
            {
                body.velocity = new Vector2(
                    body.velocity.x,
                    jumpForce
                );

                grounded = false;
            }
        }

        private void FixedUpdate()
        {
            float input = 0f;

            if (Input.GetKey(KeyCode.A) ||
                Input.GetKey(KeyCode.LeftArrow))
                input -= 1f;

            if (Input.GetKey(KeyCode.D) ||
                Input.GetKey(KeyCode.RightArrow))
                input += 1f;

            body.velocity = new Vector2(
                input * moveSpeed,
                body.velocity.y
            );
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            foreach (ContactPoint2D contact in collision.contacts)
            {
                if (contact.normal.y > 0.45f)
                {
                    grounded = true;
                    return;
                }
            }
        }

        private void OnCollisionExit2D(Collision2D collision)
        {
            grounded = false;
        }
    }
}
