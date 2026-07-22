using UnityEngine;

public class ResetPositionWhenBelowGround : MonoBehaviour
{
    [SerializeField] private Vector3 resetPosition = new Vector3(0f, 1f, 0.5f);
    [SerializeField] private float minY = 0f;

    private void Update()
    {
        if (transform.position.y < minY)
        {
            transform.position = resetPosition;

            var rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
    }
}
