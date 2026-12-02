using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CameraFollow2D : MonoBehaviour
{
    private const float FramingMargin = 0.08f;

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
            Time.deltaTime / Mathf.Max(lookAheadSmooth, 0.001f)
        );

        Vector2 focus = (Vector2)target.position + offset + currentLookAhead;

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

        bool useSafeFraming = keepTargetInView && cam.orthographic;
        Vector2 horizontalLimits = default;
        Vector2 verticalLimits = default;
        if (useSafeFraming)
        {
            GetFramingLimits(out horizontalLimits, out verticalLimits);
            desired = ClampToFraming(desired, horizontalLimits, verticalLimits);
        }
        else if (levelBounds != null)
        {
            desired = ClampToBounds(desired);
        }

        // 4. Keep the camera in front of the scene.
        desired.z = -10f;

        // 5. Smooth toward the desired position.
        Vector3 smoothedPosition = Vector3.SmoothDamp(
            followPosition,
            desired,
            ref velocity,
            smoothTime
        );

        if (useSafeFraming)
        {
            Vector3 correctedPosition = ClampToFraming(smoothedPosition, horizontalLimits, verticalLimits);
            if (correctedPosition.x != smoothedPosition.x)
                velocity.x = 0f;
            if (correctedPosition.y != smoothedPosition.y)
                velocity.y = 0f;
            smoothedPosition = correctedPosition;
        }

        Vector3 visiblePosition = smoothedPosition + (Vector3)shakeOffset;
        if (useSafeFraming)
            visiblePosition = ClampToFraming(visiblePosition, horizontalLimits, verticalLimits);
        else if (shakeOffset.sqrMagnitude > 0f && levelBounds != null)
            visiblePosition = ClampToBounds(visiblePosition);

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

    private void GetFramingLimits(out Vector2 horizontal, out Vector2 vertical)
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

    private static Vector2 GetFramingLimitsForAxis(float targetMin, float targetMax, float halfView, Vector2 levelLimits)
    {
        float fullMin = targetMax - halfView;
        float fullMax = targetMin + halfView;
        if (fullMin > fullMax)
        {
            float center = (targetMin + targetMax) * 0.5f;
            return new Vector2(center, center);
        }

        float margin = halfView * 2f * FramingMargin;
        float paddedMin = Mathf.Max(fullMin + margin, levelLimits.x);
        float paddedMax = Mathf.Min(fullMax - margin, levelLimits.y);
        if (paddedMin <= paddedMax)
            return new Vector2(paddedMin, paddedMax);

        // Relax the margin first and move past the level bounds only as far as visibility requires.
        return new Vector2(
            Mathf.Clamp(levelLimits.x, fullMin, fullMax),
            Mathf.Clamp(levelLimits.y, fullMin, fullMax));
    }

    private static Vector3 ClampToFraming(Vector3 position, Vector2 horizontal, Vector2 vertical)
    {
        position.x = Mathf.Clamp(position.x, horizontal.x, horizontal.y);
        position.y = Mathf.Clamp(position.y, vertical.x, vertical.y);
        return position;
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
