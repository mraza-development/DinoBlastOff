using UnityEngine;

// Keeps the camera at its starting offset from Rexy, and shakes on request.
public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public float smoothTime = 0.12f;       // vertical smoothing
    public float shakeFade = 2f;           // shake strength lost per second

    Vector3 offset;
    float minY, currentY, velocityY, shake;

    void Start()
    {
        offset = transform.position - target.position;
        minY = currentY = transform.position.y;
    }

    public void Shake(float strength) => shake = Mathf.Max(shake, strength);

    void LateUpdate()
    {
        float wantedY = Mathf.Max(minY, target.position.y + offset.y);
        currentY = Mathf.SmoothDamp(currentY, wantedY, ref velocityY, smoothTime);
        Vector3 pos = new Vector3(target.position.x + offset.x, currentY, offset.z);

        shake = Mathf.Max(0f, shake - shakeFade * Time.deltaTime);
        transform.position = pos + (Vector3)(Random.insideUnitCircle * shake);
    }
}
