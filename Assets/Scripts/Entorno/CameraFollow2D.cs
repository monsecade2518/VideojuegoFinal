using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CameraFollow2D : MonoBehaviour
{
    private const float FramingMargin = 0.16f;
    private const float EdgeSmoothTime = 0.07f;
    private const float OffsetSmoothTime = 0.35f;

    [Header("Target")]
    [SerializeField] private Transform target;
    [SerializeField] private Vector2 offset = Vector2.zero; // Shift the framing, e.g. (0, 1) to see more above the player.

    [Header("Axes")]
    [SerializeField] private bool followX = true;
    [SerializeField] private bool followY = true;
    [SerializeField] private float fixedY = 0f; // Used when followY is false.

    [Header("Smoothing")]
    [SerializeField] private float smoothTime = 0.2f; // Lower = snappier. SmoothDamp is frame-rate independent.

    [Header("Dead Zone")]
    [SerializeField] private Vector2 deadZone = Vector2.zero;

    [Header("Look Ahead")]
    [SerializeField] private float lookAheadDistance = 0f;
    [SerializeField] private float lookAheadSmooth = 0.5f;

    [Header("Bounds")]
    [SerializeField] private BoxCollider2D levelBounds; // Optional, clamps the camera to the level.
    [SerializeField] private bool keepTargetInView;

    private Camera cam;
    private SpriteRenderer[] targetSprites;
    private Vector3 velocity; // Internal state for SmoothDamp.
    private Vector3 lastTargetPos;
    private Vector2 currentLookAhead;
    private float currentOffsetY;
    private float offsetVelocityY;
    private Vector2 shakeOffset;
    private Vector3 appliedShakeOffset;

    private void Awake()
    {
        cam = GetComponent<Camera>();
    }

    private void OnEnable()
    {
        velocity = Vector3.zero;
        currentLookAhead = Vector2.zero;
        currentOffsetY = offset.y;
        offsetVelocityY = 0f;

        if (target != null)
        {
            lastTargetPos = target.position;
        }
    }

    // LateUpdate runs after every Update, so the target has already moved this frame.
    private void LateUpdate()
    {
        if (target == null)
            return;

        float deltaTime = Time.deltaTime;
        bool useSafeFraming = keepTargetInView && cam.orthographic;
        if (useSafeFraming && deltaTime > 0f)
            currentOffsetY = Mathf.SmoothDamp(currentOffsetY, offset.y, ref offsetVelocityY, OffsetSmoothTime,
                Mathf.Infinity, deltaTime);

        Vector3 followPosition = transform.position - appliedShakeOffset;
        Vector3 desired = followPosition;

        // 1. Look-ahead based on the target's movement direction.
        Vector3 targetDelta = target.position - lastTargetPos;
        lastTargetPos = target.position;

        Vector2 lookGoal = Vector2.zero;

        if (lookAheadDistance > 0f && targetDelta.sqrMagnitude > 0.0001f)
        {
            lookGoal = ((Vector2)targetDelta).normalized * lookAheadDistance;
        }

        currentLookAhead = Vector2.Lerp(
            currentLookAhead,
            lookGoal,
            deltaTime / Mathf.Max(lookAheadSmooth, 0.001f)
        );

        Vector2 framingOffset = new Vector2(offset.x, useSafeFraming ? currentOffsetY : offset.y);
        Vector2 focus = (Vector2)target.position + framingOffset + currentLookAhead;

        // 2. Dead zone: only move when the focus point leaves the box.
        if (followX)
        {
            float dx = focus.x - followPosition.x;

            if (Mathf.Abs(dx) > deadZone.x)
            {
                desired.x = focus.x - Mathf.Sign(dx) * deadZone.x;
            }
        }

        if (followY)
        {
            float dy = focus.y - followPosition.y;

            if (Mathf.Abs(dy) > deadZone.y)
            {
                desired.y = focus.y - Mathf.Sign(dy) * deadZone.y;
            }
        }
        else
        {
            desired.y = fixedY;
        }

        if (!useSafeFraming && levelBounds != null)
        {
            desired = ClampToBounds(desired);
        }

        // 4. Keep the camera in front of the scene.
        desired.z = -10f;

        // 5. Smooth toward the desired position.
        Vector3 smoothedPosition;
        Vector3 visiblePosition;
        if (useSafeFraming)
        {
            GetFramingLimits(out FramingLimits horizontal, out FramingLimits vertical);
            smoothedPosition = new Vector3(
                SmoothFramingAxis(followPosition.x, desired.x, horizontal, ref velocity.x, deltaTime),
                SmoothFramingAxis(followPosition.y, desired.y, vertical, ref velocity.y, deltaTime),
                Mathf.SmoothDamp(followPosition.z, desired.z, ref velocity.z, smoothTime));
            visiblePosition = smoothedPosition + (Vector3)shakeOffset;
            visiblePosition.x = Mathf.Clamp(visiblePosition.x, horizontal.Visible.x, horizontal.Visible.y);
            visiblePosition.y = Mathf.Clamp(visiblePosition.y, vertical.Visible.x, vertical.Visible.y);
        }
        else
        {
            smoothedPosition = Vector3.SmoothDamp(followPosition, desired, ref velocity, smoothTime);
            visiblePosition = smoothedPosition + (Vector3)shakeOffset;
            if (shakeOffset.sqrMagnitude > 0f && levelBounds != null)
                visiblePosition = ClampToBounds(visiblePosition);
        }

        appliedShakeOffset = visiblePosition - smoothedPosition;
        transform.position = visiblePosition;
    }

    public void SetShakeOffset(Vector2 offset)
    {
        shakeOffset = offset;
        if (offset.sqrMagnitude == 0f && appliedShakeOffset.sqrMagnitude > 0f)
        {
            transform.position -= appliedShakeOffset;
            appliedShakeOffset = Vector3.zero;
        }
    }

    private void OnDisable()
    {
        SetShakeOffset(Vector2.zero);
    }

    private void GetFramingLimits(out FramingLimits horizontal, out FramingLimits vertical)
    {
        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;
        Bounds targetBounds = GetTargetBounds();
        Vector2 levelX = new Vector2(float.NegativeInfinity, float.PositiveInfinity);
        Vector2 levelY = levelX;
        if (levelBounds != null)
        {
            Bounds level = levelBounds.bounds;
            levelX = GetLevelLimits(level.min.x, level.max.x, halfWidth);
            levelY = GetLevelLimits(level.min.y, level.max.y, halfHeight);
        }

        horizontal = GetFramingLimitsForAxis(targetBounds.min.x, targetBounds.max.x, halfWidth, levelX);
        vertical = GetFramingLimitsForAxis(targetBounds.min.y, targetBounds.max.y, halfHeight, levelY);
    }

    private Bounds GetTargetBounds()
    {
        targetSprites ??= target.GetComponentsInChildren<SpriteRenderer>(true);
        Bounds bounds = new Bounds(target.position, Vector3.zero);
        bool hasSpriteBounds = false;
        foreach (SpriteRenderer renderer in targetSprites)
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                renderer.sprite == null || renderer.forceRenderingOff)
                continue;

            if (hasSpriteBounds)
                bounds.Encapsulate(renderer.bounds);
            else
                bounds = renderer.bounds;
            hasSpriteBounds = true;
        }

        return bounds;
    }

    private static Vector2 GetLevelLimits(float levelMin, float levelMax, float halfView)
    {
        float min = levelMin + halfView;
        float max = levelMax - halfView;
        if (min > max)
            min = max = (levelMin + levelMax) * 0.5f;
        return new Vector2(min, max);
    }

    private static FramingLimits GetFramingLimitsForAxis(float targetMin, float targetMax, float halfView, Vector2 levelLimits)
    {
        float fullMin = targetMax - halfView;
        float fullMax = targetMin + halfView;
        if (fullMin > fullMax)
        {
            float center = (targetMin + targetMax) * 0.5f;
            Vector2 centered = new Vector2(center, center);
            return new FramingLimits(centered, centered);
        }

        // Keep level bounds whenever the sprite still fits in the viewport.
        Vector2 visible = new Vector2(
            Mathf.Clamp(levelLimits.x, fullMin, fullMax),
            Mathf.Clamp(levelLimits.y, fullMin, fullMax));
        float margin = Mathf.Min(halfView * 2f * FramingMargin, (fullMax - fullMin) * 0.5f);
        Vector2 preferred = new Vector2(
            Mathf.Clamp(fullMin + margin, visible.x, visible.y),
            Mathf.Clamp(fullMax - margin, visible.x, visible.y));
        return new FramingLimits(preferred, visible);
    }

    private float SmoothFramingAxis(float position, float desired, FramingLimits limits, ref float axisVelocity,
        float deltaTime)
    {
        float preferredPosition = Mathf.Clamp(desired, limits.Preferred.x, limits.Preferred.y);
        float proximity = Mathf.Max(
            Mathf.InverseLerp(limits.Preferred.x, limits.Visible.x, position),
            Mathf.InverseLerp(limits.Preferred.y, limits.Visible.y, position));
        float response = Mathf.SmoothStep(smoothTime, Mathf.Min(smoothTime, EdgeSmoothTime), proximity);
        float next = deltaTime > 0f
            ? Mathf.SmoothDamp(position, preferredPosition, ref axisVelocity, response, Mathf.Infinity, deltaTime)
            : position;
        float corrected = Mathf.Clamp(next, limits.Visible.x, limits.Visible.y);
        if (corrected != next)
            axisVelocity = 0f;
        return corrected;
    }

    private readonly struct FramingLimits
    {
        public readonly Vector2 Preferred;
        public readonly Vector2 Visible;

        public FramingLimits(Vector2 preferred, Vector2 visible)
        {
            Preferred = preferred;
            Visible = visible;
        }
    }

    private Vector3 ClampToBounds(Vector3 pos)
    {
        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;

        Bounds b = levelBounds.bounds;

        float minX = b.min.x + halfWidth;
        float maxX = b.max.x - halfWidth;

        float minY = b.min.y + halfHeight;
        float maxY = b.max.y - halfHeight;

        pos.x = minX > maxX
            ? b.center.x
            : Mathf.Clamp(pos.x, minX, maxX);

        pos.y = minY > maxY
            ? b.center.y
            : Mathf.Clamp(pos.y, minY, maxY);

        return pos;
    }

    // Draws the dead zone in the Scene view.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;

        Gizmos.DrawWireCube(
            transform.position,
            new Vector3(deadZone.x * 2f, deadZone.y * 2f, 0f)
        );
    }
    public void SetOffsetY(float newY)
    {
        offset.y = newY;
    }
}
