using UnityEngine;

public class MoveAndRotateObject : MonoBehaviour
{
    [SerializeField] private Vector3 position1;
    [SerializeField] private Vector3 position2;
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float rotationSpeed = 60f;
    [SerializeField] private bool shouldMove = true;
    [SerializeField] private bool shouldRotate = true;

    private Vector3 targetPosition;

    private void Start()
    {
        targetPosition = position1;
    }

    private void FixedUpdate()
    {
        if (shouldMove)
        {
            if (Vector3.Distance(transform.position, targetPosition) < 0.01f)
                targetPosition = targetPosition == position1 ? position2 : position1;

            transform.position =
                Vector3.MoveTowards(transform.position, targetPosition, moveSpeed * Time.fixedDeltaTime);
        }

        if (shouldRotate)
            transform.Rotate(Vector3.up, rotationSpeed * Time.fixedDeltaTime);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(position1, 1f);
        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(position2, 1f);
        Gizmos.color = Color.green;
        Gizmos.DrawLine(position1, position2);
    }
}