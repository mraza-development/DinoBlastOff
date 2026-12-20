using UnityEngine;

// Two camera jobs: a slow close-up for the menu, and the side view that follows Rexy in play.
public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public Vector3 menuOffset = new Vector3(-2.2f, 1.6f, -7.5f);
    public Vector3 playOffset = new Vector3(8f, 3f, -23f);
    public Vector3 roadOffset = new Vector3(3.5f, 2f, -13.5f);   // closer during the run-up
    public RexyController rexy;
    public float zoomSpeed = 1.1f;         // road -> play
    public float blendSpeed = 2.5f;        // menu -> play
    public float smoothTime = 0.12f;       // vertical smoothing
    public float shakeFade = 2f;           // shake strength lost per second

    const float WideAspect = 2.45f;        // narrower screens than this see less, so the menu camera moves back

    float blend, zoom, currentY, velocityY, shake;

    void Start() => currentY = target.position.y + roadOffset.y;

    public void Shake(float strength) => shake = Mathf.Max(shake, strength);

    // Skips the fly-out from the menu, used when a run starts after a restart.
    public void SnapToPlay() => blend = 1f;

    void LateUpdate()
    {
        bool menu = GameManager.State == GameState.Menu;
        blend = Mathf.MoveTowards(blend, menu ? 0f : 1f, blendSpeed * Time.unscaledDeltaTime);
        float smooth = Mathf.SmoothStep(0f, 1f, blend);

        Vector3 sway = new Vector3(Mathf.Sin(Time.time * 0.4f) * 0.8f, Mathf.Sin(Time.time * 0.3f) * 0.2f, 0f);
        float back = rexy.catalog.Dino.menuDistance * Mathf.Max(1f, WideAspect * Screen.height / Screen.width);
        Vector3 menuPos = target.position + new Vector3(menuOffset.x, menuOffset.y, menuOffset.z * back) + sway;

        bool road = rexy.Current < RexyController.State.Flying;
        zoom = Mathf.MoveTowards(zoom, road ? 0f : 1f, zoomSpeed * Time.deltaTime);
        Vector3 offset = Vector3.Lerp(roadOffset, playOffset, Mathf.SmoothStep(0f, 1f, zoom));

        float wantedY = target.position.y + offset.y;
        currentY = Mathf.SmoothDamp(currentY, wantedY, ref velocityY, smoothTime);
        Vector3 playPos = new Vector3(target.position.x + offset.x, currentY, offset.z);

        shake = Mathf.Max(0f, shake - shakeFade * Time.deltaTime);
        transform.position = Vector3.Lerp(menuPos, playPos, smooth) + (Vector3)(Random.insideUnitCircle * shake);
    }
}
