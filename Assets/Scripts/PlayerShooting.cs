using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerShooting : MonoBehaviour
{
    [Header("카메라")]
    [SerializeField] private Camera shootingCamera;

    [Header("게임 연결")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private CrosshairUI crosshairUI;
    [SerializeField] private ShootingStats shootingStats;
    [SerializeField] private PlayerWeapon playerWeapon;

    [Header("효과음")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip shotClip;
    [SerializeField] private AudioClip hitClip;
    [SerializeField] private AudioClip forbiddenHitClip;

    [Header("실행 중 상태 확인용 - 직접 수정하지 않음")]
    [SerializeField] private int currentAmmo;
    [SerializeField] private bool isReloading;
    [SerializeField] private float reloadRemaining;

    private WeaponData currentWeapon;
    private float nextShotTime;

    public int CurrentAmmo => currentAmmo;
    public bool IsReloading => isReloading;
    public float ReloadRemaining => reloadRemaining;

    // 타임어택에서만 탄약 소모와 재장전을 생략한다.
    // 일시정지 여부와 관계없이 선택된 모드의 탄약 규칙을 유지한다.
    public bool HasInfiniteAmmo =>
        gameManager != null &&
        gameManager.IsTimeAttack;

    public int MagazineSize =>
        currentWeapon != null
            ? Mathf.Max(1, currentWeapon.MagazineSize)
            : 0;

    private void Awake()
    {
        FindPlayerWeapon();
    }

    public void Configure(GameManager manager, Camera camera)
    {
        ResetFeedback();

        gameManager = manager;
        shootingCamera = camera;

        playerWeapon = shootingCamera != null
            ? shootingCamera.GetComponentInParent<PlayerWeapon>()
            : null;

        currentWeapon = null;
        currentAmmo = 0;

        FindPlayerWeapon();
        SyncEquippedWeapon();
    }

    private void FindPlayerWeapon()
    {
        if (playerWeapon != null)
            return;

        if (shootingCamera != null)
        {
            playerWeapon =
                shootingCamera.GetComponentInParent<PlayerWeapon>();
        }

        if (playerWeapon == null)
        {
            playerWeapon = GetComponentInParent<PlayerWeapon>();
        }
    }

    private void SyncEquippedWeapon()
    {
        FindPlayerWeapon();

        WeaponData equippedWeapon = playerWeapon != null
            ? playerWeapon.EquippedWeapon
            : null;

        if (currentWeapon == equippedWeapon)
            return;

        // 총기가 변경되면 이전 재장전을 취소하고 새 탄창을 채운다.
        ResetFeedback();

        currentWeapon = equippedWeapon;
        currentAmmo = MagazineSize;
    }

    private void Update()
    {
        // 허브에서도 총기 장착 상태를 반영한다.
        SyncEquippedWeapon();

        // 모드 전환 시 남아 있는 재장전 상태도 정리한다.
        if (HasInfiniteAmmo)
        {
            CancelReload();
        }

        if (gameManager == null ||
            !gameManager.IsPlaying ||
            !gameManager.CanLook ||
            gameManager.IsTracking)
        {
            return;
        }

        if (currentWeapon == null || shootingCamera == null)
            return;

        // 설치 중에는 사격과 재장전 입력을 처리하지 않는다.
        if (gameManager.IsRoundPlanting)
        {
            CancelReload();
            return;
        }

        // 타임어택에서는 재장전 시간과 R키 입력을 처리하지 않는다.
        if (!HasInfiniteAmmo)
        {
            // 일시정지 중에는 위에서 반환하므로 재장전 시간도 멈춘다.
            UpdateReload();

            Keyboard keyboard = Keyboard.current;

            if (keyboard != null &&
                keyboard.rKey.wasPressedThisFrame)
            {
                // 재장전을 시작한 프레임에는 사격하지 않는다.
                if (TryStartReload())
                    return;
            }
        }

        if (isReloading)
            return;

        Mouse mouse = Mouse.current;

        if (mouse == null)
            return;

        if (!gameManager.IsMemory && shootingStats == null)
            return;

        bool automatic =
            currentWeapon.FireMode == WeaponFireMode.Automatic;

        // 반응속도 측정에서는 새 클릭만 인정한다.
        if (gameManager.IsReactionTime)
        {
            automatic = false;
        }

        bool wantsToShoot = automatic
            ? mouse.leftButton.isPressed
            : mouse.leftButton.wasPressedThisFrame;

        // 타임어택에서는 남은 탄약 수로 사격을 제한하지 않는다.
        bool outOfAmmo =
            !HasInfiniteAmmo && currentAmmo <= 0;

        if (!wantsToShoot ||
            Time.time < nextShotTime ||
            outOfAmmo)
        {
            return;
        }

        if (!gameManager.TryBeginShot())
            return;

        nextShotTime =
            Time.time + Mathf.Max(0.01f, currentWeapon.FireInterval);

        // 명중으로 모드가 끝날 수 있으므로 탄약과 반동을 먼저 처리한다.
        if (!HasInfiniteAmmo)
        {
            currentAmmo--;
        }

        if (playerWeapon != null)
        {
            playerWeapon.PlayRecoil();
        }

        if (gameManager.Player != null)
        {
            gameManager.Player.AddCameraRecoil(
                currentWeapon.CameraRecoilPitch,
                currentWeapon.CameraRecoilSpeed,
                currentWeapon.CameraRecoilReturnSpeed,
                currentWeapon.CameraRecoilReturnDelay,
                currentWeapon.CameraRecoilMaxAngle
            );
        }

        Shoot(currentWeapon);
    }

    private bool TryStartReload()
    {
        // 다른 경로에서 호출되더라도 타임어택 재장전은 차단한다.
        if (HasInfiniteAmmo ||
            currentWeapon == null ||
            isReloading ||
            currentAmmo >= MagazineSize)
        {
            return false;
        }

        isReloading = true;
        reloadRemaining = Mathf.Max(
            0.1f,
            currentWeapon.ReloadDuration
        );

        PlaySound(currentWeapon.ReloadClip);
        return true;
    }

    private void UpdateReload()
    {
        if (!isReloading)
            return;

        reloadRemaining = Mathf.Max(
            0f,
            reloadRemaining - Time.deltaTime
        );

        if (reloadRemaining > 0f)
            return;

        // 예비 탄약은 무제한이므로 탄창을 최대치까지 채운다.
        currentAmmo = MagazineSize;
        isReloading = false;
    }

    public void CancelReload()
    {
        if (isReloading && audioSource != null)
        {
            audioSource.Stop();
        }

        isReloading = false;
        reloadRemaining = 0f;
    }

    public void ResetForAttempt()
    {
        SyncEquippedWeapon();
        ResetFeedback();

        // 모드 시작, 다음 단계, 재도전 시 정상 탄창 수로 초기화한다.
        // 타임어택에서는 이 값을 소모하지 않는다.
        currentAmmo = MagazineSize;
    }

    private void Shoot(WeaponData weapon)
    {
        bool isMemory = gameManager.IsMemory;
        bool isDefense = gameManager.IsDefense;
        bool isRound = gameManager.IsRoundSession;

        // 방아쇠를 당긴 횟수는 한 번씩 기록한다.
        if (!isMemory)
        {
            shootingStats.RegisterShot();
        }

        // 기존 사격장 도전과제에는 방어·라운드 모드 사격을 포함하지 않는다.
        if (!isDefense &&
            !isRound &&
            AchievementManager.Instance != null)
        {
            AchievementManager.Instance.RecordShot();
        }

        AudioClip currentShotClip =
            weapon.ShotClip != null ? weapon.ShotClip : shotClip;

        PlaySound(currentShotClip);

        Physics.SyncTransforms();

        if (playerWeapon != null)
        {
            playerWeapon.BeginShotEffects();
        }

        if (isRound)
        {
            ShootRound(weapon);
            return;
        }

        if (isDefense)
        {
            ShootDefense(weapon);
            return;
        }

        // 기존 사격장 모드의 명중 처리는 유지한다.
        Ray ray = shootingCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        ShootingTarget target = null;

        bool hasHit = Physics.Raycast(
            ray,
            out RaycastHit hit,
            weapon.ShootingDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );

        ShowShotTracer(
            ray,
            hasHit,
            hit,
            weapon.ShootingDistance
        );

        if (hasHit)
        {
            target = hit.collider.GetComponentInParent<ShootingTarget>();
        }

        if (isMemory)
        {
            HandleMemoryShot(target);
            return;
        }

        if (target == null ||
            gameManager.ActiveSpawner == null ||
            !gameManager.ActiveSpawner.OwnsTarget(target))
        {
            return;
        }

        shootingStats.RegisterHit(target.Type);

        if (AchievementManager.Instance != null)
        {
            AchievementManager.Instance.RecordHit(target.Type);
        }

        PlaySound(
            target.IsForbidden ? forbiddenHitClip : hitClip
        );

        if (crosshairUI != null)
        {
            crosshairUI.ShowHit(target.IsForbidden);
        }

        target.Hit();
    }

    private void ShootRound(WeaponData weapon)
    {
        Ray centerRay = shootingCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        int pelletCount = Mathf.Max(1, weapon.PelletsPerShot);

        float spread = Mathf.Tan(
            Mathf.Clamp(weapon.SpreadAngle, 0f, 30f)
            * Mathf.Deg2Rad
        );

        Vector3 cameraRight = shootingCamera.transform.right;
        Vector3 cameraUp = shootingCamera.transform.up;

        Dictionary<RoundEnemy, float> damageByEnemy =
            new Dictionary<RoundEnemy, float>();

        // 모든 산탄의 충돌 대상을 먼저 확인한다.
        // 도중에 적을 제거해서 뒤쪽 적까지 맞는 현상을 방지한다.
        for (int i = 0; i < pelletCount; i++)
        {
            Vector2 offset = spread > 0f
                ? Random.insideUnitCircle * spread
                : Vector2.zero;

            Vector3 direction = (
                centerRay.direction
                + cameraRight * offset.x
                + cameraUp * offset.y
            ).normalized;

            Ray pelletRay = new Ray(
                centerRay.origin,
                direction
            );

            bool hasHit = Physics.Raycast(
                pelletRay,
                out RaycastHit hit,
                weapon.ShootingDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );

            ShowShotTracer(
                pelletRay,
                hasHit,
                hit,
                weapon.ShootingDistance
            );

            if (!hasHit)
                continue;

            RoundEnemy enemy =
                hit.collider.GetComponentInParent<RoundEnemy>();

            if (enemy == null ||
                !enemy.isActiveAndEnabled ||
                !enemy.IsAlive)
            {
                continue;
            }

            if (damageByEnemy.TryGetValue(
                enemy,
                out float accumulatedDamage))
            {
                damageByEnemy[enemy] =
                    accumulatedDamage + weapon.Damage;
            }
            else
            {
                damageByEnemy.Add(enemy, weapon.Damage);
            }
        }

        bool hitAnyEnemy = false;

        // 같은 적에게 맞은 산탄의 피해를 합산한다.
        foreach (KeyValuePair<RoundEnemy, float> entry in damageByEnemy)
        {
            if (entry.Key.TakeDamage(gameManager, entry.Value))
            {
                hitAnyEnemy = true;
            }
        }

        // 산탄 여러 개가 맞아도 효과는 발사 한 번당 한 번만 재생한다.
        if (hitAnyEnemy)
        {
            PlaySound(hitClip);

            if (crosshairUI != null)
            {
                crosshairUI.ShowHit(false);
            }
        }
    }

    private void ShootDefense(WeaponData weapon)
    {
        DefenseModeController defense = gameManager.ActiveDefense;

        if (defense == null)
            return;

        Ray centerRay = shootingCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        int pelletCount = Mathf.Max(1, weapon.PelletsPerShot);

        float spread = Mathf.Tan(
            Mathf.Clamp(weapon.SpreadAngle, 0f, 30f)
            * Mathf.Deg2Rad
        );

        Vector3 cameraRight = shootingCamera.transform.right;
        Vector3 cameraUp = shootingCamera.transform.up;

        Dictionary<DefenseEnemy, float> damageByEnemy =
            new Dictionary<DefenseEnemy, float>();

        // 모든 산탄의 충돌 대상을 먼저 조사한 뒤 피해를 적용한다.
        for (int i = 0; i < pelletCount; i++)
        {
            Vector2 offset = spread > 0f
                ? Random.insideUnitCircle * spread
                : Vector2.zero;

            Vector3 direction = (
                centerRay.direction
                + cameraRight * offset.x
                + cameraUp * offset.y
            ).normalized;

            Ray pelletRay = new Ray(
                centerRay.origin,
                direction
            );

            bool hasHit = Physics.Raycast(
                pelletRay,
                out RaycastHit hit,
                weapon.ShootingDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );

            ShowShotTracer(
                pelletRay,
                hasHit,
                hit,
                weapon.ShootingDistance
            );

            if (!hasHit)
                continue;

            DefenseEnemy enemy =
                hit.collider.GetComponentInParent<DefenseEnemy>();

            if (enemy == null ||
                !enemy.isActiveAndEnabled ||
                !enemy.IsAlive)
            {
                continue;
            }

            if (damageByEnemy.TryGetValue(
                enemy,
                out float accumulatedDamage))
            {
                damageByEnemy[enemy] =
                    accumulatedDamage + weapon.Damage;
            }
            else
            {
                damageByEnemy.Add(enemy, weapon.Damage);
            }
        }

        bool hitAnyEnemy = false;

        foreach (KeyValuePair<DefenseEnemy, float> entry in damageByEnemy)
        {
            if (defense.ApplyDamage(entry.Key, entry.Value))
            {
                hitAnyEnemy = true;
            }
        }

        if (hitAnyEnemy)
        {
            PlaySound(hitClip);

            if (crosshairUI != null)
            {
                crosshairUI.ShowHit(false);
            }
        }

        // 해당 사격의 피해를 모두 처리한 뒤 전멸 승리를 확인한다.
        defense.CheckEliminationVictory();
    }

    private void HandleMemoryShot(ShootingTarget target)
    {
        TargetSpawner activeSpawner = gameManager.ActiveSpawner;

        bool hitMemoryTarget =
            target != null &&
            target.isActiveAndEnabled &&
            target.IsMemoryTarget &&
            activeSpawner != null &&
            target.MemoryOwner == activeSpawner &&
            activeSpawner.OwnsTarget(target);

        if (!hitMemoryTarget)
        {
            // 빈 공간이나 벽을 맞혀도 순서 진행은 유지한다.
            // 기억력 모드에서는 실제 발사에 따라 탄약을 소모한다.
            gameManager.SubmitMemoryShot(null);
            return;
        }

        // 정답 명중 기록은 GameManager에서 처리한다.
        bool correct = gameManager.SubmitMemoryShot(target);

        if (correct)
        {
            PlaySound(hitClip);

            if (crosshairUI != null)
            {
                crosshairUI.ShowHit(false);
            }
        }
        else
        {
            PlaySound(forbiddenHitClip);

            if (crosshairUI != null)
            {
                crosshairUI.ShowHit(true);
            }
        }
    }

    private void ShowShotTracer(
        Ray ray,
        bool hasHit,
        RaycastHit hit,
        float shootingDistance)
    {
        if (playerWeapon == null)
            return;

        Vector3 endPosition = hasHit
            ? hit.point
            : ray.GetPoint(Mathf.Max(0f, shootingDistance));

        playerWeapon.ShowShotTracer(endPosition);
    }

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }

    public void ResetFeedback()
    {
        CancelReload();
        nextShotTime = 0f;

        if (playerWeapon != null)
        {
            playerWeapon.ResetShotEffects();
            playerWeapon.ResetRecoil();
        }

        if (gameManager != null && gameManager.Player != null)
        {
            gameManager.Player.ResetCameraRecoil();
        }

        if (audioSource != null)
        {
            audioSource.Stop();
        }
    }

    private void OnDisable()
    {
        ResetFeedback();
    }
}