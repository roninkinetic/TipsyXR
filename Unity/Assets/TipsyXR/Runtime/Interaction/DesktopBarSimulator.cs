using UnityEngine;
using UnityEngine.XR;

namespace TipsyXR.Interaction
{
    // Lets the first bar slice be exercised in Play mode before a headset is connected.
    [DefaultExecutionOrder(-20)]
    public sealed class DesktopBarSimulator : MonoBehaviour
    {
        public Camera View;
        public Transform Rig;
        public XRHand LeftHand;
        public XRHand RightHand;
        public float MoveSpeed = 1.4f;
        public float LookSensitivity = 2f;
        public bool EnabledWithoutHeadset = true;

        float distance = .7f, tilt, yaw, pitch;
        Quaternion objectRotation;
        bool activeLastFrame;
        readonly InteractionRay selectionRay = new InteractionRay();
        IXRDragSelectable dragTarget;

        void Start()
        {
            if (!View) View = Camera.main;
            if (View) { yaw = View.transform.eulerAngles.y; pitch = View.transform.eulerAngles.x; }
        }

        void Update()
        {
            bool xrActive = Application.isMobilePlatform || XRSettings.isDeviceActive
                || InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;
            bool active = EnabledWithoutHeadset && !xrActive && View && RightHand;
            if (!active)
            {
                if (activeLastFrame)
                {
                    EndDrag();
                    if (LeftHand) LeftHand.StopSimulation();
                    if (RightHand) RightHand.StopSimulation();
                }
                activeLastFrame = false;
                return;
            }
            activeLastFrame = true;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxisRaw("Mouse X") * LookSensitivity;
                pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * LookSensitivity, -75f, 75f);
                View.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            }
            var movement = Vector3.zero;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) movement += Vector3.forward;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) movement += Vector3.back;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) movement += Vector3.left;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) movement += Vector3.right;
            var forward = Vector3.ProjectOnPlane(View.transform.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            var move = (right * movement.x + forward * movement.z).normalized * MoveSpeed * Time.deltaTime;
            (Rig ? Rig : View.transform).position += move;

            var ray = View.ScreenPointToRay(Input.mousePosition);
            bool mouseDown = Input.GetMouseButton(0);
            if (dragTarget != null)
            {
                if (mouseDown) dragTarget.UpdateDrag(ray);
                else EndDrag();
            }
            if (Input.GetMouseButtonDown(0))
            {
                if (selectionRay.TryFind(ray, 4f, ~0, out var hit, out var target))
                {
                    if (target is IXRDragSelectable draggable)
                    {
                        if (draggable.BeginDrag(ray)) dragTarget = draggable;
                    }
                    else target?.Select();
                    var item = target == null ? hit.collider.GetComponentInParent<Grabbable>() : null;
                    if (item)
                    {
                        distance = Vector3.Dot(item.transform.position - ray.origin, ray.direction);
                        objectRotation = item.transform.rotation;
                        tilt = 0f;
                        RightHand.SetSimulationPose(item.transform.position, objectRotation, true, false);
                        RightHand.TryGrab(item, alignToGrip: false);
                    }
                }
            }
            distance = Mathf.Clamp(distance + Input.mouseScrollDelta.y * .07f, .25f, 2.5f);
            tilt = Mathf.MoveTowards(tilt, Input.GetKey(KeyCode.T) ? 145f : 0f, Time.deltaTime * 210f);
            var rotation = RightHand.HeldObject
                ? Quaternion.AngleAxis(tilt, View.transform.right) * objectRotation
                : Quaternion.LookRotation(ray.direction, Vector3.up);
            RightHand.SetSimulationPose(ray.GetPoint(distance), rotation, mouseDown && dragTarget == null, Input.GetKey(KeyCode.Space));
            if (LeftHand)
                LeftHand.SetSimulationPose(View.transform.TransformPoint(new Vector3(-.25f, -.25f, .45f)),
                    View.transform.rotation, false, false);
#endif
        }

        void OnDisable()
        {
            EndDrag();
            if (LeftHand) LeftHand.StopSimulation();
            if (RightHand) RightHand.StopSimulation();
        }

        void OnApplicationFocus(bool focused) { if (!focused) EndDrag(); }

        void EndDrag()
        {
            dragTarget?.EndDrag();
            dragTarget = null;
        }
    }
}
