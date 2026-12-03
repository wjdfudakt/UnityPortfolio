using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class PlayerShotFeedback : MonoBehaviour
{
    [Header("총구")]
    [SerializeField] private Transform muzzlePoint;
    [SerializeField] private GameObject muzzleFlash;

    [Header("탄환 궤적")]
    [SerializeField] private Material tracerMaterial;

    [SerializeField, Min(0.001f)]
    private float tracerWidth = 0.004f;

    [Tooltip("화면에 표시되는 짧은 궤적의 길이")]
    [SerializeField, Min(0.01f)]
    private float tracerLength = 0.5f;

    [Tooltip("시각적인 궤적의 이동 속도. 실제 피해 판정과는 별개입니다.")]
    [SerializeField, Min(1f)]
    private float tracerSpeed = 500f;

    [Header("섬광")]
    [SerializeField, Min(0.01f)]
    private float flashDuration = 0.04f;

    private class TracerState
    {
        public LineRenderer Line;
        public Vector3 Origin;
        public Vector3 Direction;
        public float TotalDistance;
        public float HeadDistance;
        public int SpawnFrame;
        public bool Active;
    }

    private readonly List<TracerState> tracers =
        new List<TracerState>();

    private Vector3 shotOrigin;
    private int lastShotFrame = -1;
    private float flashRemaining;

    private void Awake()
    {
        ResetEffects();
    }

    public void BeginShot()
    {
        if (!isActiveAndEnabled || muzzlePoint == null)
            return;

        shotOrigin = muzzlePoint.position;
        lastShotFrame = Time.frameCount;
        flashRemaining = Mathf.Max(0.01f, flashDuration);

        if (muzzleFlash != null)
        {
            muzzleFlash.SetActive(true);
        }

        // 이전 탄환의 궤적은 각자 이동을 마치도록 둔다.
    }

    public void ShowTracer(Vector3 endPosition)
    {
        if (!isActiveAndEnabled ||
            muzzlePoint == null ||
            tracerMaterial == null ||
            lastShotFrame != Time.frameCount)
        {
            return;
        }

        Vector3 difference = endPosition - shotOrigin;
        float distance = difference.magnitude;

        if (distance <= 0.001f)
            return;

        TracerState tracer = GetAvailableTracer();

        tracer.Origin = shotOrigin;
        tracer.Direction = difference / distance;
        tracer.TotalDistance = distance;

        tracer.HeadDistance = Mathf.Min(
            Mathf.Max(0.01f, tracerLength),
            distance
        );

        tracer.SpawnFrame = Time.frameCount;
        tracer.Active = true;

        tracer.Line.sharedMaterial = tracerMaterial;
        tracer.Line.startWidth = Mathf.Max(0.001f, tracerWidth);
        tracer.Line.endWidth = tracer.Line.startWidth * 0.5f;

        UpdateTracerPositions(tracer);
        tracer.Line.enabled = true;
    }

    private TracerState GetAvailableTracer()
    {
        foreach (TracerState tracer in tracers)
        {
            if (!tracer.Active && tracer.Line != null)
            {
                return tracer;
            }
        }

        GameObject tracerObject = new GameObject(
            "PlayerTracer_" + tracers.Count
        );

        tracerObject.transform.SetParent(transform, false);
        tracerObject.layer = gameObject.layer;

        LineRenderer line =
            tracerObject.AddComponent<LineRenderer>();

        line.enabled = false;
        line.useWorldSpace = true;
        line.loop = false;
        line.positionCount = 2;
        line.alignment = LineAlignment.View;

        line.startColor = Color.white;
        line.endColor = Color.white;

        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;

        TracerState newTracer = new TracerState
        {
            Line = line
        };

        tracers.Add(newTracer);
        return newTracer;
    }

    private void UpdateTracerPositions(TracerState tracer)
    {
        float tailDistance = Mathf.Max(
            0f,
            tracer.HeadDistance - Mathf.Max(0.01f, tracerLength)
        );

        Vector3 tail =
            tracer.Origin + tracer.Direction * tailDistance;

        Vector3 head =
            tracer.Origin + tracer.Direction * tracer.HeadDistance;

        tracer.Line.SetPosition(0, tail);
        tracer.Line.SetPosition(1, head);
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;

        if (deltaTime <= 0f)
            return;

        if (Time.frameCount != lastShotFrame &&
            flashRemaining > 0f)
        {
            flashRemaining = Mathf.Max(
                0f,
                flashRemaining - deltaTime
            );

            if (flashRemaining <= 0f && muzzleFlash != null)
            {
                muzzleFlash.SetActive(false);
            }
        }

        foreach (TracerState tracer in tracers)
        {
            if (!tracer.Active)
                continue;

            if (tracer.Line == null)
            {
                tracer.Active = false;
                continue;
            }

            // 생성한 프레임에는 총구 앞의 짧은 궤적을 표시한다.
            if (tracer.SpawnFrame == Time.frameCount)
                continue;

            // 도착한 궤적은 다음 프레임에 숨긴다.
            if (tracer.HeadDistance >= tracer.TotalDistance)
            {
                tracer.Active = false;
                tracer.Line.enabled = false;
                continue;
            }

            tracer.HeadDistance = Mathf.Min(
                tracer.TotalDistance,
                tracer.HeadDistance
                    + Mathf.Max(1f, tracerSpeed) * deltaTime
            );

            UpdateTracerPositions(tracer);
        }
    }

    public bool IsEffectRenderer(Renderer target)
    {
        if (target == null)
            return false;

        if (muzzleFlash != null &&
            target.transform.IsChildOf(muzzleFlash.transform))
        {
            return true;
        }

        foreach (TracerState tracer in tracers)
        {
            if (tracer.Line == target)
            {
                return true;
            }
        }

        return false;
    }

    public void ResetEffects()
    {
        flashRemaining = 0f;
        lastShotFrame = -1;

        if (muzzleFlash != null)
        {
            muzzleFlash.SetActive(false);
        }

        foreach (TracerState tracer in tracers)
        {
            tracer.Active = false;

            if (tracer.Line != null)
            {
                tracer.Line.enabled = false;
            }
        }
    }

    private void OnDisable()
    {
        ResetEffects();
    }
}