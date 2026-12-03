using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(LineRenderer), typeof(AudioSource))]
public class RoundEnemyShotFeedback : MonoBehaviour
{
    [Header("총구 섬광")]
    [SerializeField] private GameObject muzzleFlash;

    [SerializeField, Min(0.01f)]
    private float flashDuration = 0.05f;

    [Header("탄환 궤적")]
    [SerializeField, Min(0.01f)]
    private float tracerDuration = 0.07f;

    [SerializeField, Min(0.001f)]
    private float tracerWidth = 0.035f;

    [Header("사격음")]
    [SerializeField] private AudioClip shotClip;

    [SerializeField, Range(0f, 1f)]
    private float shotVolume = 0.5f;

    private LineRenderer tracer;
    private AudioSource shotAudio;

    private float flashRemaining;
    private float tracerRemaining;
    private int lastShotFrame = -1;

    public Vector3 ShotOrigin => transform.position;

    private void Awake()
    {
        CacheComponents();

        tracer.useWorldSpace = true;
        tracer.loop = false;
        tracer.positionCount = 2;
        tracer.alignment = LineAlignment.View;

        tracer.startColor = Color.white;
        tracer.endColor = Color.white;

        tracer.shadowCastingMode = ShadowCastingMode.Off;
        tracer.receiveShadows = false;

        shotAudio.playOnAwake = false;
        shotAudio.loop = false;

        shotAudio.spatialBlend = 1f;
        shotAudio.dopplerLevel = 0f;
        shotAudio.rolloffMode = AudioRolloffMode.Linear;
        shotAudio.minDistance = 3f;
        shotAudio.maxDistance = 40f;

        // 기존 일시정지의 AudioListener.pause를 따른다.
        shotAudio.ignoreListenerPause = false;

        ResetFeedback();
    }

    private void CacheComponents()
    {
        if (tracer == null)
        {
            tracer = GetComponent<LineRenderer>();
        }

        if (shotAudio == null)
        {
            shotAudio = GetComponent<AudioSource>();
        }
    }

    public void PlayShot(Vector3 hitPosition)
    {
        if (!isActiveAndEnabled)
            return;

        CacheComponents();

        lastShotFrame = Time.frameCount;

        flashRemaining = Mathf.Max(0.01f, flashDuration);
        tracerRemaining = Mathf.Max(0.01f, tracerDuration);

        if (muzzleFlash != null)
        {
            muzzleFlash.SetActive(true);
        }

        tracer.startWidth = Mathf.Max(0.001f, tracerWidth);
        tracer.endWidth = tracer.startWidth * 0.5f;

        // 발사한 순간의 시작점과 도착점을 저장한다.
        // 이후 적이 회전해도 궤적은 따라 움직이지 않는다.
        tracer.SetPosition(0, ShotOrigin);
        tracer.SetPosition(1, hitPosition);
        tracer.enabled = true;

        if (shotClip != null)
        {
            shotAudio.PlayOneShot(shotClip, shotVolume);
        }
    }

    private void LateUpdate()
    {
        // 프레임이 오래 걸려도 발사한 프레임에는 효과를 보여준다.
        if (Time.frameCount == lastShotFrame)
            return;

        float deltaTime = Time.deltaTime;

        if (deltaTime <= 0f)
            return;

        if (flashRemaining > 0f)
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

        if (tracerRemaining > 0f)
        {
            tracerRemaining = Mathf.Max(
                0f,
                tracerRemaining - deltaTime
            );

            if (tracerRemaining <= 0f && tracer != null)
            {
                tracer.enabled = false;
            }
        }
    }

    public void ResetFeedback()
    {
        CacheComponents();

        flashRemaining = 0f;
        tracerRemaining = 0f;
        lastShotFrame = -1;

        if (muzzleFlash != null)
        {
            muzzleFlash.SetActive(false);
        }

        if (tracer != null)
        {
            tracer.enabled = false;
        }

        if (shotAudio != null)
        {
            shotAudio.Stop();
        }
    }

    private void OnDisable()
    {
        ResetFeedback();
    }
}