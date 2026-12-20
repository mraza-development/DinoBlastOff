using Unity.Cinemachine;
using UnityEngine;

// Chooses which Cinemachine camera is live. The Brain on the Main Camera does the moving:
//   menu camera - slow close-up of the dino on the title screen
//   road camera - close side view during the run-up
//   fly camera  - wide side view once Rexy is in the air
// Each camera follows Rexy with a Follow component. The Brain blends from one to the next,
// and Shake sends an Impulse that the live camera's Impulse Listener turns into a shake.
public class CameraDirector : MonoBehaviour
{
    const int Live = 10, Waiting = 0;
    const float WideAspect = 2.45f;        // narrower screens than this see less, so the menu camera moves back

    public RexyController rexy;
    public CinemachineBrain brain;
    public CinemachineCamera menuCam, roadCam, flyCam;
    public CinemachineImpulseSource impulse;

    [Header("Blend times (seconds)")]
    public float menuToPlayBlend = 0.4f;
    public float roadToFlyBlend = 0.9f;

    [Header("Menu sway")]
    public Vector2 swaySize = new Vector2(0.8f, 0.2f);
    public Vector2 swaySpeed = new Vector2(0.4f, 0.3f);

    CinemachineFollow menuFollow;
    Vector3 menuOffset;
    CinemachineCamera current;

    void Awake()
    {
        menuFollow = menuCam.GetComponent<CinemachineFollow>();
        menuOffset = menuFollow.FollowOffset;
    }

    public void Shake(float strength) => impulse.GenerateImpulseWithForce(strength);

    // A restart goes straight to the road camera with no fly-out from the menu.
    public void SnapToPlay() => Choose(roadCam, 0f);

    // Update, so the choice is made before the Brain moves the camera in LateUpdate.
    void Update()
    {
        if (GameManager.State == GameState.Menu)
        {
            SwayMenuCamera();
            Choose(menuCam, menuToPlayBlend);
        }
        else if (rexy.Current < RexyController.State.Flying)
            Choose(roadCam, current == menuCam ? menuToPlayBlend : roadToFlyBlend);
        else
            Choose(flyCam, current == menuCam ? menuToPlayBlend : roadToFlyBlend);
    }

    // Bigger dinos and narrow screens need the camera further back; the sway keeps the menu alive.
    void SwayMenuCamera()
    {
        float back = rexy.catalog.Dino.menuDistance * Mathf.Max(1f, WideAspect * Screen.height / Screen.width);
        Vector3 sway = new Vector3(Mathf.Sin(Time.time * swaySpeed.x) * swaySize.x, Mathf.Sin(Time.time * swaySpeed.y) * swaySize.y, 0f);
        menuFollow.FollowOffset = new Vector3(menuOffset.x, menuOffset.y, menuOffset.z * back) + sway;
    }

    // The highest priority camera is live. The blend time is set just before the switch.
    void Choose(CinemachineCamera next, float blendTime)
    {
        if (next == current) return;
        brain.DefaultBlend = blendTime > 0f
            ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, blendTime)
            : new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        if (current != null) current.Priority = Waiting;
        next.Priority = Live;
        current = next;
    }
}
