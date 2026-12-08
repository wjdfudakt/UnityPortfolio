using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using TMPro;
using System.Collections.Generic;
using UnityEngine.AI;

[DefaultExecutionOrder(-100)]
public class GameManager : MonoBehaviour
{
    [Header("Hub")]
    [SerializeField] private HubPlayerController playerPrefab;
    [SerializeField] private Transform hubSpawnPoint;
    [SerializeField] private PlayerShooting playerShooting;
    [SerializeField] private CrosshairUI crosshairUI;
    [SerializeField] private TMP_Text entryText;

    [Header("Armory UI")]
    [SerializeField] private GameObject armoryPanel;

    [Header("Defense Mode")]
    [SerializeField] private DefenseModeController defenseController;

    [Header("Round Mode")]
    [SerializeField] private RoundEnemy[] roundEnemies;

    [Header("Round Reinforcements")]
    [SerializeField] private RoundEnemy roundReinforcementPrefab;
    [SerializeField] private Transform[] roundReinforcementSpawnPoints;

    [SerializeField, Min(0.1f)]
    private float roundReinforcementInterval = 10f;

    [SerializeField, Min(1)]
    private int roundReinforcementsPerWave = 2;

    [SerializeField, Min(1)]
    private int roundMaxAliveReinforcements = 6;

    [Header("Round Reinforcements - 실행 중 확인용")]
    [SerializeField] private float roundReinforcementRemaining;

    // 처음부터 배치한 적과 구분해서 관리한다.
    private readonly List<RoundEnemy> roundReinforcements =
        new List<RoundEnemy>();

    private int roundReinforcementSpawnIndex;

    [Header("Round Bomb")]
    [SerializeField] private BoxCollider roundPlantZone;
    [SerializeField] private Collider[] roundFloorColliders;
    [SerializeField] private GameObject roundObjectivePrefab;

    [SerializeField, Min(0.1f)]
    private float roundPlantDuration = 3f;

    [SerializeField, Min(1f)]
    private float roundActivationDuration = 60f;

    [SerializeField, Min(0.6f)]
    private float roundPlantDistance = 0.9f;

    [Header("Round Bomb - 실행 중 확인용")]
    [SerializeField] private bool roundIsPlanting;
    [SerializeField] private bool roundBombPlanted;
    [SerializeField] private float roundPlantElapsed;
    [SerializeField] private float roundBombRemaining;

    private GameObject roundObjectiveInstance;

    private Vector3 roundPlantPosition;
    private Vector3 roundPlantPlayerPosition;
    private Quaternion roundPlantRotation;

    [Header("Round Retake")]
    [SerializeField, Min(0f)]
    private float roundRetakeDelay = 8f;

    [SerializeField, Min(0.1f)]
    private float roundDefuseDuration = 3f;

    [SerializeField, Min(0.5f)]
    private float roundDefuseDistance = 1.5f;

    [Header("Round Retake - 실행 중 확인용")]
    [SerializeField] private float roundRetakeRemaining;
    [SerializeField] private RoundEnemy roundDefusingEnemy;
    [SerializeField] private float roundDefuseElapsed;

    public RoundEnemy RoundDefusingEnemy =>
    IsRoundSession && !hasEnded
        ? roundDefusingEnemy
        : null;

    public float RoundDefuseDistance =>
        Mathf.Max(0.5f, roundDefuseDistance);

    public bool IsRoundRetakeReady =>
        IsRoundSession &&
        !hasEnded &&
        roundBombPlanted &&
        roundObjectiveInstance != null &&
        roundRetakeRemaining <= 0f;

    public bool IsRoundPlanting =>
        IsRoundSession && roundIsPlanting;

    public bool IsRoundBombPlanted =>
        IsRoundSession && roundBombPlanted;

    public Transform RoundObjectiveTransform =>
        roundObjectiveInstance != null
            ? roundObjectiveInstance.transform
            : null;

    [Header("Round Player Health")]
    [SerializeField, Min(1f)]
    private float roundMaxPlayerHealth = 100f;
    [SerializeField]
    private float roundCurrentPlayerHealth;
    public float RoundMaxPlayerHealth =>
        Mathf.Max(1f, roundMaxPlayerHealth);
    public float RoundCurrentPlayerHealth =>
        roundCurrentPlayerHealth;
    public bool IsRoundSession =>
        hasSession && IsRoundMode;

    [Header("Achievement UI")]
    [SerializeField] private GameObject achievementsPanel;

    [Header("Game Duration")]
    [SerializeField] private float gameDuration = 60f;
    [SerializeField] private float timeAttackDuration = 60f;

    [Header("Managers")]
    [SerializeField] private TargetSpawner targetSpawner;
    [SerializeField] private ScoreManager scoreManager;
    [SerializeField] private ShootingStats shootingStats;

    [Header("Game UI")]
    [SerializeField] private TMP_Text timeText;

    [FormerlySerializedAs("roundText")]
    [SerializeField] private TMP_Text modeStatusText;

    [Header("Result UI")]
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TMP_Text resultTitle;
    [SerializeField] private TMP_Text finalScoreText;
    [SerializeField] private TMP_Text resultStatsText;
    [SerializeField] private TMP_Text bestScoreText;

    [FormerlySerializedAs("nextRoundButton")]
    [SerializeField] private GameObject nextStageButton;

    [SerializeField] private GameObject restartButton;
    [SerializeField] private TMP_Text restartButtonText;

    [Header("Pause UI")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject exitModeButton;

    [Header("score mode Settings")]
    [SerializeField] private int firstTargetScore = 100;

    [FormerlySerializedAs("scoreIncreasePerRound")]
    [SerializeField] private int scoreIncreasePerStage = 50;

    [Header("Stage Progression")]
    [FormerlySerializedAs("resultEveryNRounds")]
    [SerializeField, Min(1)]
    private int resultEveryNStages = 5;

    [FormerlySerializedAs("nextRoundDelay")]
    [SerializeField, Min(0f)]
    private float nextStageDelay = 1f;

    [Header("score mode Penalty")]
    [SerializeField, Min(1)]
    private int maxForbiddenHits = 3;

    [Header("Tracking")]
    [SerializeField] private Camera trackingCamera;
    [SerializeField] private TMP_Text trackingProgressText;

    [SerializeField, Min(0.1f)]
    private float trackingStartSpeed = 2f;

    [SerializeField, Min(0f)]
    private float trackingAcceleration = 0.1f;

    [SerializeField, Min(0.1f)]
    private float trackingLoseDuration = 3f;

    [SerializeField, Min(0.1f)]
    private float trackingRecoveryDuration = 1f;

    [Header("Reaction Test")]
    [SerializeField, Min(1)]
    private int reactionAttempts = 10;

    [SerializeField, Min(0.1f)]
    private float minReactionWait = 1f;

    [SerializeField, Min(0.1f)]
    private float maxReactionWait = 3f;

    [SerializeField, Min(0.1f)]
    private float reactionFeedbackDuration = 0.8f;

    [Header("Memory Shooting")]
    [SerializeField, Min(1)]
    private int memoryFirstSequenceLength = 3;

    [SerializeField, Min(0.1f)]
    private float memoryPrepareDuration = 1f;

    [SerializeField, Min(0.1f)]
    private float memoryCueDuration = 0.6f;

    [SerializeField, Min(0.1f)]
    private float memoryGapDuration = 0.25f;

    [SerializeField, Min(0.1f)]
    private float memoryFirstAnswerDuration = 15f;

    [FormerlySerializedAs("memoryExtraSecondsPerRound")]
    [SerializeField, Min(0f)]
    private float memoryExtraSecondsPerStage = 2f;

    // 허브 진행 정보
    private HubPlayerController player;
    private ModeEntrance activeEntrance;
    private ModeEntrance promptOwner;

    private bool hasSession;
    private bool lastRunCompleted;
    private bool initialized;

    // 단계 자동 진행
    private bool autoNextStagePending;
    private float autoNextStageTime;

    // 반응속도 모드
    private enum ReactionState
    {
        None,
        Waiting,
        TargetVisible,
        Feedback,
        Complete
    }

    private ReactionState reactionState;

    private double reactionNextTime;
    private double reactionSpawnTime;
    private int reactionSpawnFrame;

    private int completedAttempts;
    private int earlyClicks;
    private double totalReactionSeconds;

    private double fastestReactionSeconds =
        double.PositiveInfinity;

    // 트래킹 모드
    private Transform trackingTarget;

    private Vector3 trackingMinPosition;
    private Vector3 trackingMaxPosition;

    private Vector2 trackingPhase;
    private Vector2 trackingDirection;

    private float trackingElapsedTime;
    private float trackingSuccessTime;
    private float trackingCurrentSpeed;
    private float trackingLostTime;
    private float trackingHoldTime;

    // 도전과제용 연속 조준 시간.
    // 회복 시간과 별도로 측정한다.
    private float trackingConsecutiveAimTime;

    // 메모리 모드
    private enum MemoryState
    {
        None,
        Preparing,
        Showing,
        Gap,
        Answering,
        Complete
    }

    private MemoryState memoryState;

    private ShootingTarget[] memoryTargets;
    private int[] memorySequence;

    private int memoryShowingIndex;
    private int memoryCorrectCount;
    private int memoryShotCount;
    private int memoryAnswerStartFrame = -1;

    private float memoryPhaseRemaining;
    private float memoryAnswerDuration;
    private float memoryAnswerStartTime;
    private float memoryAnswerEndTime;
    private float memoryAnswerElapsed;

    private string memoryFailureReason = "";

    // 기존 최고 기록을 유지하기 위해 저장 키는 그대로 사용한다.
    private const string BestScoreKey =
        "ShootingRange_BestScore";

    private const string TimeAttackBestHitsKey =
        "ShootingRange_TimeAttack_BestHits";

    private const string ReactionBestKey =
        "ShootingRange_Reaction_BestAverageMs_";

    // 공통 진행 상태
    private bool isPaused;
    private bool hasEnded;

    private int resumeFrame = -1;
    private float endTime;

    // score mode와 메모리 모드에서 사용하는 진행 단계
    private static int stageIndex;
    private bool scoreStageCleared;

    public HubPlayerController Player => player;

    public TargetSpawner ActiveSpawner =>
        hasSession ? targetSpawner : null;

    public DefenseModeController ActiveDefense =>
        hasSession && IsDefense ? defenseController : null;

    public bool IsDefensePlanting =>
        IsDefense &&
        defenseController != null &&
        defenseController.IsPlanting;

    public bool IsArmoryOpen =>
        armoryPanel != null &&
        armoryPanel.activeSelf;

    public bool IsAchievementsOpen =>
        achievementsPanel != null &&
        achievementsPanel.activeSelf;

    public bool InputReady =>
        initialized &&
        Application.isFocused &&
        Time.frameCount > resumeFrame;

    public bool CanLook =>
        InputReady &&
        !isPaused &&
        !IsAchievementsOpen &&
        !IsArmoryOpen &&
        (!hasSession || !hasEnded) &&
        Cursor.lockState == CursorLockMode.Locked;

    public bool IsHub => CanLook && !hasSession;

    // 허브와 플레이 중인 방어 모드에서 이동할 수 있다.
    // 허브와 진행 중인 방어·라운드 모드에서 이동할 수 있다.
    public bool CanMove =>
        CanLook &&
        !IsRoundPlanting &&
        (
            !hasSession ||
            ((IsDefense || IsRoundMode) && IsPlaying)
        );

    public bool CanEnterZone => IsHub;

    public bool CanChangeWeapon =>
        InputReady &&
        !hasSession &&
        !isPaused &&
        !IsAchievementsOpen;

    public bool IsScoreMode =>
        GameSettings.SelectedMode == GameMode.Score;

    public bool IsTimeAttack =>
        GameSettings.SelectedMode == GameMode.TimeAttack;

    public bool IsReactionTime =>
        GameSettings.SelectedMode == GameMode.ReactionTime;

    public bool IsTracking =>
        GameSettings.SelectedMode == GameMode.Tracking;

    public bool IsMemory =>
        GameSettings.SelectedMode == GameMode.Memory;

    public bool IsDefense =>
        GameSettings.SelectedMode == GameMode.Defense;

    public bool IsRoundMode =>
        GameSettings.SelectedMode == GameMode.Round;

    public int CurrentStage => stageIndex + 1;

    private int TargetScore =>
        firstTargetScore + stageIndex * scoreIncreasePerStage;

    private int MemorySequenceLength =>
        memorySequence == null ? 0 : memorySequence.Length;

    public bool IsPlaying
    {
        get
        {
            return hasSession &&
                   InputReady &&
                   !hasEnded &&
                   !isPaused &&
                   !autoNextStagePending &&
                   (
                       IsReactionTime ||
                       IsTracking ||
                       IsMemory ||
                       IsDefense ||
                       IsRoundMode ||
                       Time.time < endTime
                   );
        }
    }

    public bool CanAnswerMemory =>
        IsMemory &&
        IsPlaying &&
        memoryState == MemoryState.Answering &&
        Time.frameCount > memoryAnswerStartFrame &&
        Time.time < memoryAnswerEndTime;

    private void Start()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;

        if (achievementsPanel != null)
            achievementsPanel.SetActive(false);

        if (armoryPanel != null)
            armoryPanel.SetActive(false);

        hasSession = false;
        hasEnded = false;
        isPaused = false;

        stageIndex = 0;
        targetSpawner = null;

        ResetMemoryState();

        if (!ValidateRequiredReferences())
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            enabled = false;
            return;
        }

        maxForbiddenHits = Mathf.Max(1, maxForbiddenHits);
        reactionAttempts = Mathf.Max(1, reactionAttempts);
        minReactionWait = Mathf.Max(0.1f, minReactionWait);
        maxReactionWait = Mathf.Max(minReactionWait, maxReactionWait);

        reactionFeedbackDuration =
            Mathf.Max(0.1f, reactionFeedbackDuration);

        resultPanel.SetActive(false);
        pausePanel.SetActive(false);

        if (nextStageButton != null)
            nextStageButton.SetActive(false);

        if (exitModeButton != null)
            exitModeButton.SetActive(false);

        if (entryText != null)
            entryText.gameObject.SetActive(false);

        SetModeHUD(false);

        player = Instantiate(playerPrefab);
        player.Initialize(this);
        player.Teleport(hubSpawnPoint);

        trackingCamera = player.ViewCamera;
        playerShooting.Configure(this, trackingCamera);

        initialized = true;
        resumeFrame = Time.frameCount;

        StopRoundEnemies();
        ApplyCursor();
    }

    private bool ValidateRoundReinforcementSetup()
    {
        if (roundReinforcementPrefab == null)
        {
            Debug.LogError(
                "Round Reinforcement Prefab에 증원용 프리팹을 연결하세요.",
                this
            );
            return false;
        }

        NavMeshAgent prefabAgent =
            roundReinforcementPrefab.GetComponent<NavMeshAgent>();

        if (!roundReinforcementPrefab.gameObject.activeSelf ||
            !roundReinforcementPrefab.enabled ||
            prefabAgent == null ||
            !prefabAgent.enabled ||
            roundReinforcementPrefab.EyePoint == null ||
            roundReinforcementPrefab.Role != RoundEnemyRole.Guard)
        {
            Debug.LogError(
                "증원 프리팹의 활성화, NavMeshAgent, Eye Point와 Guard 역할을 확인하세요.",
                this
            );
            return false;
        }

        if (roundReinforcementSpawnPoints == null ||
            roundReinforcementSpawnPoints.Length == 0)
        {
            Debug.LogError(
                "Round Reinforcement Spawn Points에 생성 지점을 연결하세요.",
                this
            );
            return false;
        }

        foreach (Transform point in roundReinforcementSpawnPoints)
        {
            if (point == null || !point.gameObject.activeInHierarchy)
            {
                Debug.LogError(
                    "증원 생성 지점이 비어 있거나 비활성화되어 있습니다.",
                    this
                );
                return false;
            }
        }

        return true;
    }

    private void UpdateRoundReinforcements()
    {
        if (!IsRoundSession ||
            !IsPlaying ||
            !CanLook ||
            !IsRoundRetakeReady ||
            Time.deltaTime <= 0f)
        {
            return;
        }

        // 처치된 증원은 삭제하고 생존 제한에서 제외한다.
        for (int i = roundReinforcements.Count - 1; i >= 0; i--)
        {
            RoundEnemy enemy = roundReinforcements[i];

            if (enemy != null && enemy.IsAlive)
                continue;

            if (enemy != null)
            {
                if (roundDefusingEnemy == enemy)
                {
                    ResetRoundDefuse();
                }

                enemy.gameObject.SetActive(false);
                Destroy(enemy.gameObject);
            }

            roundReinforcements.RemoveAt(i);
        }

        // 첫 증원은 Retake 대기가 끝난 시점에 바로 생성한다.
        // 두 번째부터는 이 타이머로 생성 간격을 계산한다.
        roundReinforcementRemaining = Mathf.Max(
            0f,
            roundReinforcementRemaining - Time.deltaTime
        );

        if (roundReinforcementRemaining > 0f)
            return;

        roundReinforcementRemaining =
            Mathf.Max(0.1f, roundReinforcementInterval);

        int availableSlots =
            Mathf.Max(1, roundMaxAliveReinforcements)
            - roundReinforcements.Count;

        if (availableSlots <= 0)
            return;

        int requestedCount = Mathf.Min(
            Mathf.Max(1, roundReinforcementsPerWave),
            availableSlots
        );

        SpawnRoundReinforcementWave(requestedCount);
    }

    private void SpawnRoundReinforcementWave(int requestedCount)
    {
        if (roundReinforcementPrefab == null ||
            roundReinforcementSpawnPoints == null ||
            roundReinforcementSpawnPoints.Length == 0)
        {
            return;
        }

        int pointCount = roundReinforcementSpawnPoints.Length;
        int spawnedCount = 0;

        // 한 번의 증원에서는 각 생성 지점을 최대 한 번씩 사용한다.
        for (int checkedCount = 0;
             checkedCount < pointCount && spawnedCount < requestedCount;
             checkedCount++)
        {
            int index = roundReinforcementSpawnIndex % pointCount;

            roundReinforcementSpawnIndex =
                (index + 1) % pointCount;

            Transform point = roundReinforcementSpawnPoints[index];

            if (!TryGetRoundReinforcementPosition(
                point,
                out Vector3 position))
            {
                continue;
            }

            Quaternion rotation = Quaternion.Euler(
                0f,
                point.eulerAngles.y,
                0f
            );

            RoundEnemy enemy = Instantiate(
                roundReinforcementPrefab,
                position,
                rotation
            );

            enemy.name = "RoundReinforcement";

            if (!enemy.BeginRun(this))
            {
                enemy.gameObject.SetActive(false);
                Destroy(enemy.gameObject);
                continue;
            }

            // 해체 판정과 일시정지 처리에도 포함되도록 먼저 등록한다.
            roundReinforcements.Add(enemy);
            enemy.SetSimulationEnabled(true);

            spawnedCount++;
        }

        if (spawnedCount == 0)
        {
            Debug.LogWarning(
                "증원을 생성하지 못했습니다. 생성 지점의 빈 공간과 " +
                "폭탄까지의 NavMesh 경로를 확인하세요. 다음 주기에 다시 시도합니다.",
                this
            );
        }
    }

    private bool TryGetRoundReinforcementPosition(
        Transform point,
        out Vector3 position)
    {
        position = Vector3.zero;

        if (point == null ||
            !point.gameObject.activeInHierarchy ||
            roundReinforcementPrefab == null ||
            RoundObjectiveTransform == null)
        {
            return false;
        }

        NavMeshAgent prefabAgent =
            roundReinforcementPrefab.GetComponent<NavMeshAgent>();

        if (prefabAgent == null)
            return false;

        NavMeshQueryFilter filter = new NavMeshQueryFilter
        {
            agentTypeID = prefabAgent.agentTypeID,
            areaMask = prefabAgent.areaMask
        };

        if (!NavMesh.SamplePosition(
            point.position,
            out NavMeshHit spawnHit,
            0.5f,
            filter))
        {
            return false;
        }

        // 다른 층의 NavMesh를 생성 위치로 선택하지 않는다.
        if (Mathf.Abs(spawnHit.position.y - point.position.y) > 0.3f)
            return false;

        Vector3 objectivePosition = RoundObjectiveTransform.position;

        if (!NavMesh.SamplePosition(
            objectivePosition,
            out NavMeshHit objectiveHit,
            0.6f,
            filter))
        {
            return false;
        }

        if (Mathf.Abs(
            objectiveHit.position.y - objectivePosition.y) > 0.3f)
        {
            return false;
        }

        NavMeshPath path = new NavMeshPath();

        if (!NavMesh.CalculatePath(
            spawnHit.position,
            objectiveHit.position,
            filter,
            path) ||
            path.status != NavMeshPathStatus.PathComplete)
        {
            return false;
        }

        // 적의 몸이 들어갈 공간을 확인한다.
        float radius = Mathf.Max(0.1f, prefabAgent.radius) + 0.1f;
        float height = Mathf.Max(prefabAgent.height, radius * 2f);

        Vector3 feet = spawnHit.position + Vector3.up * 0.05f;

        Vector3 bottom = feet + Vector3.up * radius;
        Vector3 top = feet + Vector3.up * (height - radius);

        Physics.SyncTransforms();

        if (Physics.CheckCapsule(
            bottom,
            top,
            radius,
            Physics.AllLayers,
            QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        position = spawnHit.position;
        return true;
    }

    private void ClearRoundReinforcements()
    {
        foreach (RoundEnemy enemy in roundReinforcements)
        {
            if (enemy == null)
                continue;

            if (roundDefusingEnemy == enemy)
            {
                ResetRoundDefuse();
            }

            enemy.EndRun();
            enemy.gameObject.SetActive(false);
            Destroy(enemy.gameObject);
        }

        roundReinforcements.Clear();

        roundReinforcementRemaining = 0f;
        roundReinforcementSpawnIndex = 0;
    }

    private void UpdateRoundEnemySimulation()
    {
        bool canAct =
            hasSession &&
            IsRoundMode &&
            IsPlaying &&
            CanLook;

        if (roundEnemies != null)
        {
            foreach (RoundEnemy enemy in roundEnemies)
            {
                if (enemy != null)
                {
                    enemy.SetSimulationEnabled(canAct);
                }
            }
        }

        foreach (RoundEnemy enemy in roundReinforcements)
        {
            if (enemy != null)
            {
                enemy.SetSimulationEnabled(canAct);
            }
        }
    }

    private bool BeginRoundEnemies()
    {
        StopRoundEnemies();

        if (roundEnemies == null || roundEnemies.Length == 0)
        {
            Debug.LogError(
                "GameManager의 Round Enemies에 배치한 적들을 연결하세요.",
                this
            );
            return false;
        }

        // 먼저 모든 참조를 확인한다.
        for (int i = 0; i < roundEnemies.Length; i++)
        {
            if (roundEnemies[i] == null ||
                !roundEnemies[i].isActiveAndEnabled)
            {
                Debug.LogError(
                    "Round Enemies의 " + i +
                    "번 적이 비어 있거나 비활성화되어 있습니다.",
                    this
                );
                return false;
            }
        }

        foreach (RoundEnemy enemy in roundEnemies)
        {
            if (!enemy.BeginRun(this))
            {
                // 일부 적만 시작된 경우에도 모두 정지한다.
                StopRoundEnemies();
                return false;
            }
        }

        return true;
    }

    private void StopRoundEnemies()
    {
        if (roundEnemies != null)
        {
            foreach (RoundEnemy enemy in roundEnemies)
            {
                if (enemy != null)
                {
                    enemy.EndRun();
                }
            }
        }

        foreach (RoundEnemy enemy in roundReinforcements)
        {
            if (enemy != null)
            {
                enemy.EndRun();
            }
        }
    }

    private bool ValidateRequiredReferences()
    {
        string missing = "";

        void Check(UnityEngine.Object reference, string fieldName)
        {
            if (reference == null)
                missing += "- " + fieldName + "\n";
        }

        Check(playerPrefab, "Hub → Player Prefab");

        if (playerPrefab != null)
        {
            Check(
                playerPrefab.ViewCamera,
                "Player 프리팹 → HubPlayerController → View Camera"
            );
        }

        Check(hubSpawnPoint, "Hub → Hub Spawn Point");
        Check(playerShooting, "Hub → Player Shooting");

        Check(scoreManager, "Managers → Score Manager");
        Check(shootingStats, "Managers → Shooting Stats");

        Check(timeText, "Game UI → Time Text");
        Check(modeStatusText, "Game UI → Mode Status Text");

        Check(
            trackingProgressText,
            "Tracking → Tracking Progress Text"
        );

        Check(resultPanel, "Result UI → Result Panel");
        Check(resultTitle, "Result UI → Result Title");
        Check(finalScoreText, "Result UI → Final Score Text");
        Check(resultStatsText, "Result UI → Result Stats Text");
        Check(bestScoreText, "Result UI → Best Score Text");

        Check(restartButton, "Result UI → Restart Button");
        Check(restartButtonText, "Result UI → Restart Button Text");

        Check(pausePanel, "Pause UI → Pause Panel");

        if (string.IsNullOrEmpty(missing))
            return true;

        Debug.LogError(
            "다음 필수 항목이 연결되지 않았습니다:\n" + missing,
            this
        );

        return false;
    }

    private void Update()
    {
        if (!initialized)
            return;

        Keyboard keyboard = Keyboard.current;

        // 총기 선택 창에서 ESC를 누르면 이 창만 닫는다.
        if (IsArmoryOpen)
        {
            if (keyboard != null &&
                keyboard.escapeKey.wasPressedThisFrame)
            {
                CloseArmory();
            }

            return;
        }

        // 도전과제 창에서 ESC를 누르면 이 창만 닫는다.
        if (IsAchievementsOpen)
        {
            if (keyboard != null &&
                keyboard.escapeKey.wasPressedThisFrame)
            {
                CloseAchievements();
            }

            return;
        }

        if (keyboard != null &&
            keyboard.escapeKey.wasPressedThisFrame &&
            !(hasSession && hasEnded))
        {
            if (isPaused)
                ResumeGame();
            else
                PauseGameWithReason("ESC_INPUT");
        }

        if (keyboard != null &&
            keyboard.jKey.wasPressedThisFrame &&
            IsHub)
        {
            OpenAchievements();
            return;
        }

        // 허브에서 B 키로 총기 선택 창을 연다.
        if (keyboard != null &&
            keyboard.bKey.wasPressedThisFrame &&
            IsHub)
        {
            OpenArmory();
            return;
        }

        // ESC 입력을 처리한 뒤 적에게 변경된 상태를 전달한다.
        UpdateRoundEnemySimulation();

        if (!hasSession || hasEnded || isPaused)
            return;

        if (IsRoundMode)
        {
            UpdateRoundBomb();
            UpdateRoundReinforcements();
            return;
        }

        // 방어 모드의 설치 및 작동 시간은 별도로 처리한다.
        if (IsDefense)
        {
            if (defenseController != null)
            {
                bool wasPlanting = defenseController.IsPlanting;

                defenseController.Tick();

                // 설치를 시작하면 진행 중인 재장전을 취소한다.
                if (!wasPlanting && defenseController.IsPlanting)
                    playerShooting.CancelReload();
            }

            return;
        }

        // 단계 클리어 후 자동 진행
        if (autoNextStagePending)
        {
            if (Time.time >= autoNextStageTime)
            {
                stageIndex++;
                BeginAttempt();
            }

            return;
        }

        if (!IsReactionTime && !IsTracking && !IsMemory)
        {
            UpdateTimeText();

            if (Time.time >= endTime)
                EndGame(IsTimeAttack);
        }
    }

    private void LateUpdate()
    {
        if (!IsPlaying || IsAchievementsOpen)
            return;

        if (IsMemory)
        {
            UpdateMemory();
            return;
        }

        if (IsTracking)
        {
            UpdateTracking();
            return;
        }

        if (!IsReactionTime)
            return;

        // 해당 프레임의 사격 입력을 처리한 뒤 표적을 생성한다.
        if (reactionState == ReactionState.Waiting &&
            Time.timeAsDouble >= reactionNextTime)
        {
            bool spawned = targetSpawner.SpawnReactionTarget(
                OnReactionTargetHit
            );

            if (!spawned)
            {
                reactionState = ReactionState.None;
                timeText.text = "Check Reaction Setup";

                Debug.LogError(
                    "반응속도 타겟을 생성하지 못했습니다. " +
                    "TargetSpawner의 연결과 활성 상태를 확인해 주세요.",
                    this
                );

                return;
            }

            reactionSpawnTime = Time.timeAsDouble;
            reactionSpawnFrame = Time.frameCount;

            reactionState = ReactionState.TargetVisible;
            timeText.text = "Hit!";
        }
        else if (reactionState == ReactionState.Feedback &&
                 Time.timeAsDouble >= reactionNextTime)
        {
            BeginReactionWait();
        }
    }

    // --------------------------------------------------
    // 메모리 모드
    // --------------------------------------------------

    private void InitializeMemory()
    {
        memoryTargets = targetSpawner.SpawnMemoryTargets();

        if (memoryTargets == null || memoryTargets.Length < 2)
        {
            Debug.LogError(
                "메모리 타겟을 생성하지 못했습니다. " +
                "프리팹과 Spawn Points 연결을 확인해 주세요.",
                this
            );

            CancelMode();
            return;
        }

        int sequenceLength =
            Mathf.Max(1, memoryFirstSequenceLength) + stageIndex;

        memorySequence = new int[sequenceLength];

        memoryAnswerDuration =
            Mathf.Max(0.1f, memoryFirstAnswerDuration) +
            stageIndex * Mathf.Max(0f, memoryExtraSecondsPerStage);

        memoryCorrectCount = 0;
        memoryShotCount = 0;
        memoryAnswerElapsed = 0f;
        memoryFailureReason = "";

        memorySequence[0] = Random.Range(0, memoryTargets.Length);

        for (int i = 1; i < memorySequence.Length; i++)
        {
            // 직전 타겟을 제외하고 선택한다.
            int next = Random.Range(0, memoryTargets.Length - 1);

            if (next >= memorySequence[i - 1])
                next++;

            memorySequence[i] = next;
        }

        RestartMemoryPresentation();
    }

    private void RestartMemoryPresentation()
    {
        if (memoryTargets == null || memorySequence == null)
            return;

        foreach (ShootingTarget target in memoryTargets)
        {
            if (target != null)
                target.SetMemoryCue(false);
        }

        memoryShowingIndex = 0;
        memoryState = MemoryState.Preparing;

        memoryPhaseRemaining =
            Mathf.Max(0.1f, memoryPrepareDuration);

        modeStatusText.text =
            "Memory Stage " + CurrentStage +
            "   Remember " + MemorySequenceLength;

        timeText.text = "Get Ready";
    }

    private void UpdateMemory()
    {
        if (memoryState == MemoryState.None ||
            memoryState == MemoryState.Complete)
        {
            return;
        }

        if (!MemoryTargetsAvailable())
        {
            FinishMemory(false, "Target unavailable");
            return;
        }

        if (memoryState == MemoryState.Answering)
        {
            memoryAnswerElapsed = Mathf.Clamp(
                Time.time - memoryAnswerStartTime,
                0f,
                memoryAnswerDuration
            );

            UpdateTimeText();

            if (Time.time >= memoryAnswerEndTime)
                FinishMemory(false, "Time expired");

            return;
        }

        memoryPhaseRemaining -= Time.deltaTime;

        if (memoryPhaseRemaining > 0f)
            return;

        switch (memoryState)
        {
            case MemoryState.Preparing:
                ShowMemoryCue();
                break;

            case MemoryState.Showing:
                memoryTargets[
                    memorySequence[memoryShowingIndex]
                ].SetMemoryCue(false);

                memoryState = MemoryState.Gap;

                memoryPhaseRemaining =
                    Mathf.Max(0.1f, memoryGapDuration);
                break;

            case MemoryState.Gap:
                memoryShowingIndex++;

                if (memoryShowingIndex < MemorySequenceLength)
                    ShowMemoryCue();
                else
                    BeginMemoryAnswer();
                break;
        }
    }

    private bool MemoryTargetsAvailable()
    {
        if (memoryTargets == null || memoryTargets.Length < 2)
            return false;

        foreach (ShootingTarget target in memoryTargets)
        {
            if (target == null || !target.isActiveAndEnabled)
                return false;
        }

        return true;
    }

    private void ShowMemoryCue()
    {
        memoryState = MemoryState.Showing;

        memoryPhaseRemaining =
            Mathf.Max(0.1f, memoryCueDuration);

        int targetIndex = memorySequence[memoryShowingIndex];
        memoryTargets[targetIndex].SetMemoryCue(true);

        timeText.text =
            "Watch " + (memoryShowingIndex + 1) +
            " / " + MemorySequenceLength;
    }

    private void BeginMemoryAnswer()
    {
        memoryState = MemoryState.Answering;

        memoryAnswerStartTime = Time.time;
        memoryAnswerEndTime = Time.time + memoryAnswerDuration;
        memoryAnswerStartFrame = Time.frameCount;

        memoryAnswerElapsed = 0f;

        modeStatusText.text =
            "Memory Stage " + CurrentStage +
            "   Repeat 0 / " + MemorySequenceLength;

        UpdateTimeText();
    }

    // PlayerShooting에서 한 발당 한 번 호출한다.
    // 허공이나 벽을 맞혔다면 null을 전달한다.
    public bool SubmitMemoryShot(ShootingTarget target)
    {
        if (!IsMemory ||
            !IsPlaying ||
            memoryState != MemoryState.Answering)
        {
            return false;
        }

        if (Time.time >= memoryAnswerEndTime)
        {
            FinishMemory(false, "Time expired");
            return false;
        }

        if (!CanAnswerMemory)
            return false;

        memoryShotCount++;

        memoryAnswerElapsed = Mathf.Clamp(
            Time.time - memoryAnswerStartTime,
            0f,
            memoryAnswerDuration
        );

        // 빈 공간, 벽, 다른 구역의 타겟은 무시한다.
        if (target == null ||
            !target.isActiveAndEnabled ||
            !target.IsMemoryTarget ||
            targetSpawner == null ||
            target.MemoryOwner != targetSpawner ||
            !targetSpawner.OwnsTarget(target))
        {
            return false;
        }

        int targetIndex = target.MemoryIndex;

        if (targetIndex < 0 ||
            targetIndex >= memoryTargets.Length ||
            memoryTargets[targetIndex] != target)
        {
            return false;
        }

        if (targetIndex != memorySequence[memoryCorrectCount])
        {
            if (AchievementManager.Instance != null)
                AchievementManager.Instance.RecordMemoryOrderError();

            FinishMemory(false, "Wrong order");
            return false;
        }

        // 마지막 정답도 완료 판정 전에 기록한다.
        if (AchievementManager.Instance != null)
            AchievementManager.Instance.RecordHit(TargetType.Static);

        target.ShowMemoryCorrect();
        memoryCorrectCount++;

        modeStatusText.text =
            "Memory Stage " + CurrentStage +
            "   Repeat " + memoryCorrectCount +
            " / " + MemorySequenceLength;

        if (memoryCorrectCount >= MemorySequenceLength)
            FinishMemory(true, "");

        return true;
    }

    private void FinishMemory(bool cleared, string reason)
    {
        if (!hasSession ||
            hasEnded ||
            memoryState == MemoryState.None ||
            memoryState == MemoryState.Complete)
        {
            return;
        }

        if (memoryState == MemoryState.Answering)
        {
            memoryAnswerElapsed = Mathf.Clamp(
                Time.time - memoryAnswerStartTime,
                0f,
                memoryAnswerDuration
            );
        }

        memoryState = MemoryState.Complete;
        memoryFailureReason = reason;

        EndGame(cleared);
    }

    private void ResetMemoryState()
    {
        // 실제 타겟 삭제는 TargetSpawner가 담당한다.
        memoryState = MemoryState.None;
        memoryTargets = null;
        memorySequence = null;

        memoryShowingIndex = 0;
        memoryCorrectCount = 0;
        memoryShotCount = 0;
        memoryAnswerStartFrame = -1;

        memoryPhaseRemaining = 0f;
        memoryAnswerDuration = 0f;
        memoryAnswerStartTime = 0f;
        memoryAnswerEndTime = 0f;
        memoryAnswerElapsed = 0f;

        memoryFailureReason = "";
    }

    // --------------------------------------------------
    // 트래킹 모드
    // --------------------------------------------------

    private void InitializeTracking()
    {
        trackingStartSpeed = Mathf.Max(0.1f, trackingStartSpeed);
        trackingAcceleration = Mathf.Max(0f, trackingAcceleration);
        trackingLoseDuration = Mathf.Max(0.1f, trackingLoseDuration);

        trackingRecoveryDuration =
            Mathf.Max(0.1f, trackingRecoveryDuration);

        trackingHoldTime = 0f;
        trackingConsecutiveAimTime = 0f;
        trackingElapsedTime = 0f;
        trackingSuccessTime = 0f;
        trackingLostTime = 0f;
        trackingCurrentSpeed = trackingStartSpeed;

        if (trackingCamera == null)
            trackingCamera = Camera.main;

        if (targetSpawner == null ||
            trackingCamera == null ||
            trackingProgressText == null)
        {
            modeStatusText.text = "Tracking";
            timeText.text = "Check Tracking Setup";

            Debug.LogError(
                "GameManager의 Target Spawner, Tracking Camera, " +
                "Tracking Progress Text를 확인해 주세요.",
                this
            );

            return;
        }

        trackingTarget = targetSpawner.SpawnTrackingTarget(
            out trackingMinPosition,
            out trackingMaxPosition
        );

        if (trackingTarget == null)
        {
            modeStatusText.text = "Tracking";
            timeText.text = "Check Tracking Setup";
            return;
        }

        trackingPhase = new Vector2(
            (trackingMaxPosition.x - trackingMinPosition.x) * 0.5f,
            (trackingMaxPosition.y - trackingMinPosition.y) * 0.5f
        );

        float angle = Random.Range(25f, 65f) * Mathf.Deg2Rad;

        trackingDirection = new Vector2(
            Mathf.Cos(angle),
            Mathf.Sin(angle)
        );

        if (Random.value < 0.5f)
            trackingDirection.x *= -1f;

        if (Random.value < 0.5f)
            trackingDirection.y *= -1f;

        trackingProgressText.gameObject.SetActive(true);

        UpdateTrackingProgress(false);
        UpdateTimeText();

        resumeFrame = Time.frameCount;
    }

    private void UpdateTracking()
    {
        if (trackingTarget == null)
            return;

        float delta = Time.deltaTime;

        if (delta <= 0f)
            return;

        float width =
            trackingMaxPosition.x - trackingMinPosition.x;

        float height =
            trackingMaxPosition.y - trackingMinPosition.y;

        float moveDistance =
            trackingCurrentSpeed * delta +
            0.5f * trackingAcceleration * delta * delta;

        trackingPhase += trackingDirection * moveDistance;

        trackingTarget.position = new Vector3(
            trackingMinPosition.x +
                Mathf.PingPong(trackingPhase.x, width),
            trackingMinPosition.y +
                Mathf.PingPong(trackingPhase.y, height),
            (trackingMinPosition.z + trackingMaxPosition.z) * 0.5f
        );

        Physics.SyncTransforms();

        bool isOnTarget = false;

        Ray ray = trackingCamera.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        if (Physics.Raycast(
            ray,
            out RaycastHit hit,
            100f,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            isOnTarget =
                hit.transform == trackingTarget ||
                hit.transform.IsChildOf(trackingTarget);
        }

        trackingElapsedTime += delta;

        trackingCurrentSpeed =
            trackingStartSpeed +
            trackingAcceleration * trackingElapsedTime;

        if (isOnTarget)
        {
            trackingSuccessTime += delta;
            trackingConsecutiveAimTime += delta;

            trackingHoldTime = Mathf.Min(
                trackingRecoveryDuration,
                trackingHoldTime + delta
            );

            if (trackingHoldTime >= trackingRecoveryDuration)
                trackingLostTime = 0f;
        }
        else
        {
            trackingHoldTime = 0f;
            trackingConsecutiveAimTime = 0f;

            trackingLostTime = Mathf.Min(
                trackingLoseDuration,
                trackingLostTime + delta
            );
        }

        // 종료되는 마지막 프레임의 기록까지 전달한다.
        if (AchievementManager.Instance != null)
        {
            AchievementManager.Instance.RecordTracking(
                trackingElapsedTime,
                trackingConsecutiveAimTime
            );
        }

        UpdateTrackingProgress(isOnTarget);
        UpdateTimeText();

        if (trackingLostTime >= trackingLoseDuration)
            EndGame(false);
    }

    private void UpdateTrackingProgress(bool isOnTarget)
    {
        modeStatusText.text =
            "Tracking   Speed: " +
            trackingCurrentSpeed.ToString("F1");

        string status;

        if (!isOnTarget)
        {
            status = "FOLLOW TARGET";
        }
        else if (trackingHoldTime < trackingRecoveryDuration)
        {
            status =
                "RECOVER: " +
                trackingHoldTime.ToString("F1") +
                " / " +
                trackingRecoveryDuration.ToString("F1") +
                " s";
        }
        else
        {
            status = "ON TARGET";
        }

        trackingProgressText.text =
            "Survival: " +
            trackingElapsedTime.ToString("F1") +
            " s\n" +
            status;
    }

    // --------------------------------------------------
    // 반응속도 모드 및 공통 사격 허용
    // --------------------------------------------------

    private void BeginReactionWait()
    {
        targetSpawner.ClearReactionTarget();

        reactionState = ReactionState.Waiting;

        reactionNextTime = Time.timeAsDouble + Random.Range(
            minReactionWait,
            maxReactionWait
        );

        modeStatusText.text =
            "Attempt: " + (completedAttempts + 1) +
            " / " + reactionAttempts;

        timeText.text = "Wait...";
    }

    public bool TryBeginShot()
    {
        if (!IsPlaying)
            return false;

        if (IsDefensePlanting || IsRoundPlanting)
            return false;

        if (IsTracking)
            return false;

        if (IsMemory)
        {
            if (memoryState == MemoryState.Answering &&
                Time.time >= memoryAnswerEndTime)
            {
                FinishMemory(false, "Time expired");
                return false;
            }

            return CanAnswerMemory;
        }

        // score mode, 타임어택, 방어 모드는 바로 사격을 허용한다.
        if (!IsReactionTime)
            return true;

        if (reactionState == ReactionState.Waiting)
        {
            earlyClicks++;
            ShowReactionFeedback("Too Early!");
            return false;
        }

        return reactionState == ReactionState.TargetVisible &&
               Time.frameCount > reactionSpawnFrame;
    }

    private void ShowReactionFeedback(string message)
    {
        reactionState = ReactionState.Feedback;

        reactionNextTime =
            Time.timeAsDouble + reactionFeedbackDuration;

        timeText.text = message;
    }

    private void OnReactionTargetHit()
    {
        if (!IsPlaying ||
            reactionState != ReactionState.TargetVisible)
        {
            return;
        }

        double elapsed = System.Math.Max(
            0d,
            Time.timeAsDouble - reactionSpawnTime
        );

        totalReactionSeconds += elapsed;

        fastestReactionSeconds = System.Math.Min(
            fastestReactionSeconds,
            elapsed
        );

        // 초를 밀리초로 변환한다.
        if (AchievementManager.Instance != null)
        {
            AchievementManager.Instance.RecordReaction(
                (float)(elapsed * 1000d)
            );
        }

        completedAttempts++;

        if (completedAttempts >= reactionAttempts)
        {
            reactionState = ReactionState.Complete;
            EndGame(true);
        }
        else
        {
            ShowReactionFeedback(
                (elapsed * 1000d).ToString("F0") + " ms"
            );
        }
    }

    // --------------------------------------------------
    // 시간 표시
    // --------------------------------------------------

    private void UpdateTimeText()
    {
        if (IsDefense || IsRoundMode)
            return;

        if (IsMemory)
        {
            if (memoryState == MemoryState.Answering)
            {
                float remaining = Mathf.Max(
                    0f,
                    memoryAnswerEndTime - Time.time
                );

                timeText.text =
                    "Time: " + Mathf.CeilToInt(remaining);
            }

            return;
        }

        if (IsReactionTime)
            return;

        if (IsTracking)
        {
            float remainingGrace = Mathf.Max(
                0f,
                trackingLoseDuration - trackingLostTime
            );

            timeText.text =
                "Grace: " + remainingGrace.ToString("F1");

            return;
        }

        float remainingTime = Mathf.Max(0f, endTime - Time.time);

        timeText.text =
            "Time: " + Mathf.CeilToInt(remainingTime);
    }

    // --------------------------------------------------
    // 종료 및 결과 표시
    // --------------------------------------------------

    private bool TryAdvanceWithoutResult(bool cleared)
    {
        if (!cleared)
            return false;

        // score mode와 메모리 모드에만 적용한다.
        if (!IsScoreMode && !IsMemory)
            return false;

        int interval = Mathf.Max(1, resultEveryNStages);

        // 설정한 단계 간격마다 결과창을 표시한다.
        if (CurrentStage % interval == 0)
            return false;

        autoNextStagePending = true;
        autoNextStageTime = Time.time + Mathf.Max(0f, nextStageDelay);

        if (targetSpawner != null)
            targetSpawner.StopSpawning();

        resultPanel.SetActive(false);

        modeStatusText.text = IsMemory
            ? "Memory Stage " + CurrentStage + " CLEAR!"
            : "score mode   Stage " + CurrentStage + " CLEAR!";

        timeText.text = "Next: Stage " + (CurrentStage + 1);

        return true;
    }

    private void EndGame(bool cleared)
    {
        if (hasEnded || autoNextStagePending)
            return;

        playerShooting.CancelReload();

        // 결과창을 생략하는 단계도 완료 기록을 남긴다.
        // 트래킹은 생존 종료를 1회 완료로 취급한다.
        if (AchievementManager.Instance != null)
        {
            AchievementManager.Instance.FinishAttempt(
                cleared || IsTracking
            );
        }

        if (TryAdvanceWithoutResult(cleared))
            return;

        hasEnded = true;
        lastRunCompleted = cleared;

        ApplyCursor();

        scoreStageCleared = IsScoreMode && cleared;

        if (targetSpawner != null)
            targetSpawner.StopSpawning();

        UpdateTimeText();

        if (IsMemory)
        {
            resultTitle.text = cleared
                ? "MEMORY CLEAR"
                : "MEMORY FAILED";

            finalScoreText.text =
                "Stage: " + CurrentStage +
                "\nCorrect: " + memoryCorrectCount +
                " / " + MemorySequenceLength;

            resultStatsText.text =
                "Shots: " + memoryShotCount + "\n" +
                "Answer Time: " +
                memoryAnswerElapsed.ToString("F1") +
                " s";

            if (!cleared &&
                !string.IsNullOrEmpty(memoryFailureReason))
            {
                resultStatsText.text +=
                    "\nReason: " + memoryFailureReason;
            }

            timeText.text = cleared ? "Complete!" : "Failed";
        }
        else if (IsTracking)
        {
            resultTitle.text = "TRACKING FAILED";

            finalScoreText.text =
                "Survived: " +
                trackingElapsedTime.ToString("F1") +
                " s";

            float trackingAccuracy = trackingElapsedTime > 0f
                ? trackingSuccessTime / trackingElapsedTime * 100f
                : 0f;

            resultStatsText.text =
                "Tracked: " +
                trackingSuccessTime.ToString("F1") + " s\n" +
                "On Target: " +
                trackingAccuracy.ToString("F1") + "%\n" +
                "Final Speed: " +
                trackingCurrentSpeed.ToString("F1") + "\n" +
                "Lost Target: " +
                trackingLostTime.ToString("F1") + " s";
        }
        else if (IsReactionTime)
        {
            double averageMs = completedAttempts > 0
                ? totalReactionSeconds / completedAttempts * 1000d
                : 0d;

            resultTitle.text = "REACTION TEST COMPLETE";

            finalScoreText.text =
                "Average: " + averageMs.ToString("F0") + " ms";

            resultStatsText.text =
                "Fastest: " +
                (fastestReactionSeconds * 1000d).ToString("F0") +
                " ms\n" +
                "Completed: " + completedAttempts +
                " / " + reactionAttempts + "\n" +
                "Too Early: " + earlyClicks;

            timeText.text = "Complete!";

            if (completedAttempts > 0)
                UpdateReactionBest((float)averageMs);
        }
        else if (IsTimeAttack)
        {
            resultTitle.text = "TIME ATTACK COMPLETE";

            finalScoreText.text =
                "Targets Hit: " + shootingStats.StaticHits;

            resultStatsText.text =
                "Shots: " + shootingStats.TotalShots + "\n" +
                "Accuracy: " +
                shootingStats.Accuracy.ToString("F1") + "%";

            UpdateBestScore();
        }
        else
        {
            if (cleared)
            {
                resultTitle.text = "score mode CLEAR";
            }
            else if (shootingStats.ForbiddenHits >= maxForbiddenHits)
            {
                resultTitle.text =
                    "score mode FAILED\nToo Many X Targets!";
            }
            else
            {
                resultTitle.text = "score mode FAILED";
            }

            finalScoreText.text =
                "Final Score: " + scoreManager.CurrentScore +
                " / " + TargetScore;

            resultStatsText.text =
                "Shots: " + shootingStats.TotalShots + "\n" +
                "Static Hits: " + shootingStats.StaticHits + "\n" +
                "Moving Hits: " + shootingStats.MovingHits + "\n" +
                "Forbidden Hits: " + shootingStats.ForbiddenHits + "\n" +
                "Accuracy: " +
                shootingStats.Accuracy.ToString("F1") + "%";

            UpdateBestScore();
        }

        bestScoreText.gameObject.SetActive(
            !IsTracking && !IsMemory
        );

        if (nextStageButton != null)
            nextStageButton.SetActive(false);

        restartButton.SetActive(true);

        restartButtonText.text =
            lastRunCompleted ? "Continue" : "Retry";

        resultPanel.SetActive(true);
    }

    // --------------------------------------------------
    // 최고 기록
    // --------------------------------------------------

    private void UpdateReactionBest(float averageMs)
    {
        string key = ReactionBestKey + reactionAttempts;

        float best = PlayerPrefs.GetFloat(key, float.MaxValue);
        bool isNewRecord = averageMs < best;

        if (isNewRecord)
        {
            best = averageMs;

            PlayerPrefs.SetFloat(key, best);
            PlayerPrefs.Save();
        }

        bestScoreText.text =
            "Best Average: " + best.ToString("F0") + " ms";

        if (isNewRecord)
            bestScoreText.text += "  NEW!";
    }

    private void UpdateBestScore()
    {
        string key = IsTimeAttack
            ? TimeAttackBestHitsKey
            : BestScoreKey;

        int current = IsTimeAttack
            ? shootingStats.StaticHits
            : scoreManager.CurrentScore;

        int best = PlayerPrefs.GetInt(key, 0);
        bool isNewRecord = current > best;

        if (isNewRecord)
        {
            best = current;

            PlayerPrefs.SetInt(key, best);
            PlayerPrefs.Save();
        }

        bestScoreText.text =
            (IsTimeAttack ? "Best Hits: " : "Best Score: ") +
            best;

        if (isNewRecord)
            bestScoreText.text += "  NEW!";
    }

    // --------------------------------------------------
    // 일시정지 및 재개
    // --------------------------------------------------

    public void PauseGame()
    {
        PauseGameWithReason("EXTERNAL_OR_UI");
    }

    // 일시정지 이유를 기록한 뒤 기존 일시정지 처리를 실행한다.
    private void PauseGameWithReason(string reason)
    {
        if (!initialized ||
            isPaused ||
            IsAchievementsOpen ||
            IsArmoryOpen ||
            (hasSession && hasEnded))
        {
            return;
        }

        bool escapePressed =
            Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame;

        Debug.Log(
            "[PauseTrace] PAUSE" +
            " | reason=" + reason +
            " | clock=" + System.DateTime.Now.ToString("HH:mm:ss") +
            " | elapsed=" + Time.realtimeSinceStartup.ToString("F1") +
            " | frame=" + Time.frameCount +
            " | focused=" + Application.isFocused +
            " | escapePressed=" + escapePressed +
            " | hasSession=" + hasSession,
            this
        );

        // 다른 스크립트나 UI에서 호출했다면 호출 경로도 남긴다.
        if (reason == "EXTERNAL_OR_UI")
        {
            Debug.Log(
                "[PauseTrace] CALL_STACK\n" +
                System.Environment.StackTrace,
                this
            );
        }

        isPaused = true;

        if (IsDefense && defenseController != null)
            defenseController.CancelPlanting();

        Time.timeScale = 0f;
        AudioListener.pause = true;

        if (exitModeButton != null)
            exitModeButton.SetActive(hasSession);

        pausePanel.SetActive(true);

        ApplyCursor();
    }

    public void ResumeGame()
    {
        if (!initialized || !isPaused)
            return;

        isPaused = false;
        resumeFrame = Time.frameCount;

        Time.timeScale = 1f;
        AudioListener.pause = false;

        pausePanel.SetActive(false);

        if (hasSession &&
            IsReactionTime &&
            reactionState != ReactionState.None)
        {
            BeginReactionWait();
        }

        if (hasSession &&
            IsMemory &&
            (
                memoryState == MemoryState.Preparing ||
                memoryState == MemoryState.Showing ||
                memoryState == MemoryState.Gap
            ))
        {
            // 표시 중 일시정지했다면 같은 순서를 다시 보여준다.
            RestartMemoryPresentation();
        }

        ApplyCursor();
    }

    // --------------------------------------------------
    // 재시작 및 씬 이동
    // --------------------------------------------------

    public void RestartGame()
    {
        ContinueMode();
    }

    public void ReturnToMainMenu()
    {
        StopRoundEnemies();
        ResetRoundBomb();

        if (defenseController != null)
            defenseController.EndRun();

        if (AchievementManager.Instance != null)
            AchievementManager.Instance.EndSession();

        autoNextStagePending = false;
        autoNextStageTime = 0f;

        if (targetSpawner != null)
            targetSpawner.StopSpawning();

        ResetMemoryState();

        stageIndex = 0;

        Time.timeScale = 1f;
        AudioListener.pause = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        SceneManager.LoadScene("StartScene");
    }

    public void NextStage()
    {
        if ((IsScoreMode && scoreStageCleared) ||
            (IsMemory && lastRunCompleted))
        {
            ContinueMode();
        }
    }

    public static void ResetStages()
    {
        stageIndex = 0;
    }

    // --------------------------------------------------
    // score mode 실패 및 클리어 판정
    // --------------------------------------------------

    public void CheckScoreStageClear()
    {
        if (!IsScoreMode || !IsPlaying)
            return;

        if (shootingStats.ForbiddenHits >= maxForbiddenHits)
        {
            EndGame(false);
            return;
        }

        if (scoreManager.CurrentScore >= TargetScore)
            EndGame(true);
    }

    // --------------------------------------------------
    // 구역 입장 및 모드 시작
    // --------------------------------------------------

    public bool TryEnterZone(ModeEntrance entrance)
    {
        if (!CanEnterZone || entrance == null)
            return false;

        if (entrance.PlayPoint == null ||
            entrance.ExitPoint == null)
        {
            Debug.LogError(
                "입장 구역의 Play Point / Exit Point를 연결해 주세요.",
                entrance
            );
            return false;
        }

        bool enteringDefense =
            entrance.Mode == GameMode.Defense;

        bool enteringRound =
            entrance.Mode == GameMode.Round;

        bool usesTargetSpawner =
            !enteringDefense && !enteringRound;

        // 기존 사격 모드만 표적 스포너를 사용한다.
        if (usesTargetSpawner)
        {
            if (entrance.Spawner == null)
            {
                Debug.LogError(
                    "입장 구역의 Spawner를 연결해 주세요.",
                    entrance
                );
                return false;
            }

            if (!entrance.Spawner.ValidateMode(
                entrance.Mode,
                out string error))
            {
                Debug.LogError(error, entrance.Spawner);
                return false;
            }
        }

        activeEntrance = entrance;

        targetSpawner = usesTargetSpawner
            ? entrance.Spawner
            : null;

        GameSettings.SelectedMode = entrance.Mode;

        stageIndex = 0;
        hasSession = true;

        ClearEntryPrompt(null);

        // 훈련·거점 방어·라운드 모드 모두 도전과제를 기록한다.
        if (AchievementManager.Instance != null)
        {
            AchievementManager.Instance.BeginSession(
                GameSettings.SelectedMode
            );
        }

        BeginAttempt();

        return hasSession;
    }

    private void BeginAttempt()
    {
        ResetRoundBomb();

        autoNextStagePending = false;
        autoNextStageTime = 0f;

        if (activeEntrance == null ||
            activeEntrance.PlayPoint == null)
        {
            CancelMode();
            return;
        }

        // 방어 모드와 라운드 모드는 TargetSpawner 없이 시작한다.
        if (!IsDefense && !IsRoundMode)
        {
            if (targetSpawner == null)
            {
                Debug.LogError(
                    "현재 모드의 TargetSpawner가 없습니다.",
                    this
                );

                CancelMode();
                return;
            }

            if (!targetSpawner.ValidateMode(
                GameSettings.SelectedMode,
                out string error))
            {
                Debug.LogError(error, targetSpawner);
                CancelMode();
                return;
            }
        }

        Time.timeScale = 1f;
        AudioListener.pause = false;

        isPaused = false;
        hasEnded = false;
        scoreStageCleared = false;
        lastRunCompleted = false;
        endTime = 0f;

        reactionState = ReactionState.None;
        completedAttempts = 0;
        earlyClicks = 0;
        totalReactionSeconds = 0d;
        fastestReactionSeconds = double.PositiveInfinity;

        reactionNextTime = 0d;
        reactionSpawnTime = 0d;
        reactionSpawnFrame = -1;

        trackingTarget = null;

        ResetMemoryState();

        resultPanel.SetActive(false);
        pausePanel.SetActive(false);

        if (nextStageButton != null)
            nextStageButton.SetActive(false);

        player.Teleport(activeEntrance.PlayPoint);

        // 재장전과 발사 대기 시간을 초기화하고 탄창을 채운다.
        playerShooting.ResetForAttempt();

        if (crosshairUI != null)
            crosshairUI.ResetFeedback();

        shootingStats.ResetStats();
        scoreManager.ResetScore();

        SetModeHUD(true);

        resumeFrame = Time.frameCount;

        ApplyCursor();

        // 방어·라운드 모드의 분기에서 return하기 전에 기록을 시작한다.
        if (AchievementManager.Instance != null)
        {
            AchievementManager.Instance.BeginAttempt(CurrentStage);
        }

        if (IsRoundMode)
        {
            roundCurrentPlayerHealth = RoundMaxPlayerHealth;

            modeStatusText.text = "라운드 모드";
            timeText.text = "설치 구역으로 이동하세요.";

            if (!ValidateRoundBombSetup() || !ValidateRoundReinforcementSetup())
            {
                CancelMode();
                return;
            }

            if (!BeginRoundEnemies())
            {
                Debug.LogError(
                    "라운드 모드의 적을 준비하지 못했습니다.",
                    this
                );

                CancelMode();
                return;
            }

            return;
        }

        if (IsDefense)
        {
            modeStatusText.text = "거점 방어";

            if (defenseController == null ||
                !defenseController.BeginRun(this))
            {
                Debug.LogError(
                    "방어 모드를 시작하지 못했습니다. " +
                    "Defense Controller 연결을 확인하세요.",
                    this
                );

                CancelMode();
                return;
            }

            return;
        }

        targetSpawner.BeginSession(
            this,
            scoreManager,
            CurrentStage
        );

        if (IsMemory)
        {
            InitializeMemory();
        }
        else if (IsTracking)
        {
            InitializeTracking();
        }
        else if (IsReactionTime)
        {
            BeginReactionWait();
        }
        else
        {
            endTime = Time.time + Mathf.Max(
                0.1f,
                IsTimeAttack ? timeAttackDuration : gameDuration
            );

            modeStatusText.text = IsTimeAttack
                ? "Time Attack"
                : "score mode   Stage " + CurrentStage +
                  "   Target: " + TargetScore;

            UpdateTimeText();
        }
    }

    public void SetDefenseStatus(string message)
    {
        if (!hasSession || !IsDefense || hasEnded)
            return;

        timeText.text = message;
    }

    public void FinishDefense(bool cleared, string reason)
    {
        if (!hasSession || !IsDefense || hasEnded)
            return;

        hasEnded = true;
        if (AchievementManager.Instance != null)
        {
            AchievementManager.Instance.FinishAttempt(cleared);
        }
        lastRunCompleted = cleared;
        scoreStageCleared = false;

        autoNextStagePending = false;
        autoNextStageTime = 0f;

        if (defenseController != null)
            defenseController.StopRun();

        playerShooting.ResetFeedback();

        if (crosshairUI != null)
            crosshairUI.ResetFeedback();

        resultTitle.text = cleared
            ? "거점 방어 성공"
            : "거점 방어 실패";

        finalScoreText.text = reason;

        resultStatsText.text =
            "발사 횟수: " + shootingStats.TotalShots;

        bestScoreText.gameObject.SetActive(false);

        if (nextStageButton != null)
            nextStageButton.SetActive(false);

        restartButton.SetActive(true);
        restartButtonText.text = "Retry";

        modeStatusText.text = "거점 방어";
        timeText.text = cleared ? "성공!" : "실패";

        resultPanel.SetActive(true);

        ApplyCursor();
    }

    private bool ValidateRoundBombSetup()
    {
        if (roundPlantZone == null ||
            roundObjectivePrefab == null ||
            roundFloorColliders == null ||
            roundFloorColliders.Length == 0)
        {
            Debug.LogError(
                "Round Bomb의 Plant Zone, Floor Colliders, " +
                "Objective Prefab을 연결하세요.",
                this
            );
            return false;
        }

        if (!roundPlantZone.enabled ||
            !roundPlantZone.gameObject.activeInHierarchy ||
            !roundPlantZone.isTrigger)
        {
            Debug.LogError(
                "라운드 설치 구역을 활성화하고 Is Trigger를 체크하세요.",
                roundPlantZone
            );
            return false;
        }

        foreach (Collider floor in roundFloorColliders)
        {
            if (floor == null ||
                !floor.enabled ||
                !floor.gameObject.activeInHierarchy ||
                floor.isTrigger)
            {
                Debug.LogError(
                    "Round Floor Colliders에는 활성화된 바닥 Collider를 " +
                    "빈칸 없이 연결하세요. 바닥의 Is Trigger는 해제합니다.",
                    this
                );
                return false;
            }
        }

        return true;
    }

    private bool IsInsideRoundPlantZone(Vector3 worldPosition)
    {
        if (roundPlantZone == null ||
            !roundPlantZone.enabled ||
            !roundPlantZone.gameObject.activeInHierarchy)
        {
            return false;
        }

        Vector3 localPosition =
            roundPlantZone.transform.InverseTransformPoint(worldPosition);

        Bounds localBounds = new Bounds(
            roundPlantZone.center,
            roundPlantZone.size
        );

        return localBounds.Contains(localPosition);
    }

    private bool TryFindRoundPlantPosition(out Vector3 position)
    {
        position = Vector3.zero;

        if (player == null)
            return false;

        Vector3 forward = player.transform.forward;
        forward.y = 0f;
        forward.Normalize();

        Vector3 candidate =
            player.transform.position +
            forward * Mathf.Max(0.6f, roundPlantDistance);

        Ray floorRay = new Ray(
            candidate + Vector3.up * 0.5f,
            Vector3.down
        );

        bool foundFloor = false;
        float nearestDistance = float.PositiveInfinity;

        foreach (Collider floor in roundFloorColliders)
        {
            if (floor == null ||
                !floor.enabled ||
                !floor.gameObject.activeInHierarchy)
            {
                continue;
            }

            if (floor.Raycast(floorRay, out RaycastHit hit, 2f) &&
                hit.normal.y >= 0.95f &&
                hit.distance < nearestDistance)
            {
                nearestDistance = hit.distance;
                position = hit.point;
                foundFloor = true;
            }
        }

        if (!foundFloor)
            return false;

        // 현재 플레이어의 원점은 발 위치를 기준으로 한다.
        // 높은 엄폐물 위에서 아래쪽 바닥에 설치하는 것을 막는다.
        if (Mathf.Abs(player.transform.position.y - position.y) > 0.4f)
            return false;

        // 바닥과 모델이 겹치지 않도록 조금 띄운다.
        position += Vector3.up * 0.03f;

        return IsRoundPlantPositionClear(position);
    }

    private bool IsRoundPlantPositionClear(Vector3 position)
    {
        // 폭탄의 네 모서리가 설치 구역 안에 있어야 한다.
        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 corner = position +
                    new Vector3(x * 0.3f, 0.02f, z * 0.3f);

                if (!IsInsideRoundPlantZone(corner))
                    return false;
            }
        }

        // 폭탄이 들어갈 공간에 벽, 엄폐물, 적 등이 있는지 확인한다.
        // 검사 크기는 앞에서 만든 폭탄 모델보다 조금 넓다.
        Collider[] overlaps = Physics.OverlapBox(
            position + Vector3.up * 0.3f,
            new Vector3(0.3f, 0.3f, 0.3f),
            Quaternion.identity,
            Physics.AllLayers,
            QueryTriggerInteraction.Ignore
        );

        if (overlaps.Length > 0)
            return false;

        // 설치 위치가 가까워도 벽 너머라면 설치할 수 없다.
        Vector3 start = player.CenterPosition;
        Vector3 end = position + Vector3.up * 0.3f;
        Vector3 direction = end - start;
        float distance = direction.magnitude;

        if (distance <= 0.001f)
            return false;

        RaycastHit[] hits = Physics.RaycastAll(
            start,
            direction / distance,
            distance,
            Physics.AllLayers,
            QueryTriggerInteraction.Ignore
        );

        foreach (RaycastHit hit in hits)
        {
            Transform hitTransform = hit.collider.transform;

            // 플레이어 자신은 장애물에서 제외한다.
            if (hitTransform == player.transform ||
                hitTransform.IsChildOf(player.transform))
            {
                continue;
            }

            return false;
        }

        return true;
    }

    private void UpdateRoundBomb()
    {
        if (!IsRoundSession || !IsPlaying || !CanLook)
        {
            CancelRoundPlanting();
            return;
        }

        if (roundBombPlanted)
        {
            UpdatePlantedRoundBomb();
            return;
        }

        if (!IsInsideRoundPlantZone(player.CenterPosition))
        {
            CancelRoundPlanting();
            timeText.text = "설치 구역으로 이동하세요.";
            return;
        }

        Physics.SyncTransforms();

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null || !keyboard.fKey.isPressed)
        {
            CancelRoundPlanting();

            bool canPlant = TryFindRoundPlantPosition(out _);

            timeText.text = canPlant
                ? "F키를 길게 눌러 폭탄 설치"
                : "앞쪽에 설치할 공간이 없습니다.";

            return;
        }

        if (!roundIsPlanting)
        {
            if (!TryFindRoundPlantPosition(out roundPlantPosition))
            {
                timeText.text = "앞쪽에 설치할 공간이 없습니다.";
                return;
            }

            // 설치를 시작한 위치와 방향을 고정한다.
            // 설치 중 시점을 돌려도 폭탄 위치는 바뀌지 않는다.
            roundPlantPlayerPosition = player.transform.position;
            roundPlantRotation = Quaternion.Euler(
                0f,
                player.transform.eulerAngles.y,
                0f
            );

            roundPlantElapsed = 0f;
            roundIsPlanting = true;

            playerShooting.CancelReload();
        }

        // 외부 이동 처리나 적의 접근으로 설치 조건이 달라지면 취소한다.
        bool playerMoved =
            (player.transform.position - roundPlantPlayerPosition)
            .sqrMagnitude > 0.01f;

        if (playerMoved ||
            !IsRoundPlantPositionClear(roundPlantPosition))
        {
            CancelRoundPlanting();
            timeText.text = "설치가 취소되었습니다.";
            return;
        }

        roundPlantElapsed += Time.deltaTime;

        float duration = Mathf.Max(0.1f, roundPlantDuration);
        float progress = Mathf.Clamp01(roundPlantElapsed / duration);

        timeText.text =
            "폭탄 설치 중 " +
            Mathf.FloorToInt(progress * 100f) +
            "%";

        if (roundPlantElapsed < duration)
            return;

        roundObjectiveInstance = Instantiate(
            roundObjectivePrefab,
            roundPlantPosition,
            roundPlantRotation
        );

        roundObjectiveInstance.SetActive(true);

        roundBombPlanted = true;
        roundBombRemaining = Mathf.Max(1f, roundActivationDuration);

        if (AchievementManager.Instance != null)
        {
            AchievementManager.Instance.RecordRoundBombPlanted();
        }

        roundRetakeRemaining = Mathf.Max(0f, roundRetakeDelay);
        ResetRoundDefuse();

        CancelRoundPlanting();

        timeText.text =
            "설치 완료! 작동까지 " +
            roundBombRemaining.ToString("F1") +
            "초";
    }

    private void UpdatePlantedRoundBomb()
    {
        roundBombRemaining = Mathf.Max(
            0f,
            roundBombRemaining - Time.deltaTime
        );

        // 같은 프레임에 두 시간이 모두 끝나면 폭탄 작동을 먼저 처리한다.
        if (roundBombRemaining <= 0f)
        {
            FinishRound(true, "폭탄이 작동했습니다.");
            return;
        }

        roundRetakeRemaining = Mathf.Max(
            0f,
            roundRetakeRemaining - Time.deltaTime
        );

        string message =
            "폭탄 작동까지 " +
            roundBombRemaining.ToString("F1") +
            "초";

        if (roundRetakeRemaining > 0f)
        {
            timeText.text =
                message + "\n적 접근 시작까지 " +
                roundRetakeRemaining.ToString("F1") +
                "초";

            return;
        }

        if (roundDefusingEnemy != null)
        {
            bool canContinue =
                roundDefusingEnemy.CanDefuseRoundObjective(
                    RoundObjectiveTransform,
                    RoundDefuseDistance
                );

            if (!canContinue)
            {
                ResetRoundDefuse();
            }
            else
            {
                roundDefuseElapsed += Time.deltaTime;

                float duration = Mathf.Max(0.1f, roundDefuseDuration);

                if (roundDefuseElapsed >= duration)
                {
                    FinishRound(false, "적이 폭탄을 해체했습니다.");
                    return;
                }
            }
        }

        if (roundDefusingEnemy != null)
        {
            float remaining = Mathf.Max(
                0f,
                roundDefuseDuration - roundDefuseElapsed
            );

            message +=
                "\n해체 중! " +
                remaining.ToString("F1") +
                "초 남음";
        }
        else
        {
            message += "\n폭탄을 방어하세요.";
        }

        timeText.text = message;
    }

    public bool TryStartRoundDefuse(RoundEnemy enemy)
    {
        if (!IsRoundRetakeReady ||
            !IsPlaying ||
            !CanLook ||
            enemy == null)
        {
            return false;
        }

        // 처음 배치한 적과 실행 중 생성한 증원 모두 해체할 수 있다.
        bool isInitialEnemy =
            roundEnemies != null &&
            System.Array.IndexOf(roundEnemies, enemy) >= 0;

        bool isReinforcement =
            roundReinforcements.Contains(enemy);

        if (!isInitialEnemy && !isReinforcement)
        {
            return false;
        }

        // 기존 담당이 죽거나 해체 위치를 벗어났다면 담당을 해제한다.
        if (roundDefusingEnemy != null &&
            !roundDefusingEnemy.CanDefuseRoundObjective(
                RoundObjectiveTransform,
                RoundDefuseDistance))
        {
            ResetRoundDefuse();
        }

        // 다른 적이 이미 해체 중이면 담당을 빼앗지 않는다.
        if (roundDefusingEnemy != null &&
            roundDefusingEnemy != enemy)
        {
            return false;
        }

        if (!enemy.CanDefuseRoundObjective(
            RoundObjectiveTransform,
            RoundDefuseDistance))
        {
            return false;
        }

        if (roundDefusingEnemy == null)
        {
            roundDefusingEnemy = enemy;
            roundDefuseElapsed = 0f;
        }

        return true;
    }

    private void ResetRoundDefuse()
    {
        roundDefusingEnemy = null;
        roundDefuseElapsed = 0f;
    }

    private void CancelRoundPlanting()
    {
        roundIsPlanting = false;
        roundPlantElapsed = 0f;
    }

    private void ResetRoundBomb()
    {
        CancelRoundPlanting();
        ResetRoundDefuse();
        ClearRoundReinforcements();

        roundRetakeRemaining = 0f;

        roundBombPlanted = false;
        roundBombRemaining = 0f;

        if (roundObjectiveInstance != null)
        {
            roundObjectiveInstance.SetActive(false);
            Destroy(roundObjectiveInstance);
            roundObjectiveInstance = null;
        }
    }

    public bool ApplyRoundPlayerDamage(float damage)
    {
        if (!IsRoundSession ||
            !IsPlaying ||
            !CanLook ||
            roundCurrentPlayerHealth <= 0f ||
            damage <= 0f ||
            float.IsNaN(damage) ||
            float.IsInfinity(damage))
        {
            return false;
        }

        roundCurrentPlayerHealth = Mathf.Max(
            0f,
            roundCurrentPlayerHealth - damage
        );

        if (roundCurrentPlayerHealth <= 0f)
        {
            FinishRound(false, "플레이어가 사망했습니다.");
        }

        return true;
    }

    public void FinishRound(bool cleared, string reason)
    {
        if (!IsRoundSession || hasEnded)
            return;

        hasEnded = true;
        if (AchievementManager.Instance != null)
        {
            AchievementManager.Instance.FinishAttempt(cleared);
        }

        // 결과창이 열리면 진행 중이던 설치와 해체를 종료한다.
        CancelRoundPlanting();
        ResetRoundDefuse();

        lastRunCompleted = cleared;
        scoreStageCleared = false;

        autoNextStagePending = false;
        autoNextStageTime = 0f;

        StopRoundEnemies();

        playerShooting.ResetFeedback();

        if (crosshairUI != null)
        {
            crosshairUI.ResetFeedback();
        }

        resultTitle.text = cleared
            ? "라운드 성공"
            : "라운드 실패";

        finalScoreText.text = reason;

        resultStatsText.text =
            "발사 횟수: " + shootingStats.TotalShots;

        bestScoreText.gameObject.SetActive(false);

        if (nextStageButton != null)
        {
            nextStageButton.SetActive(false);
        }

        restartButton.SetActive(true);
        restartButtonText.text = "Retry";

        modeStatusText.text = "라운드 모드";
        timeText.text = cleared ? "성공!" : "실패";

        resultPanel.SetActive(true);

        ApplyCursor();
    }

    public void ContinueMode()
    {
        if (!initialized || !hasSession || !hasEnded)
            return;

        if ((IsScoreMode && scoreStageCleared) ||
            (IsMemory && lastRunCompleted))
        {
            stageIndex++;
        }

        // 라운드 모드도 같은 씬에서 다시 초기화한다.
        BeginAttempt();
    }

    public void CancelMode()
    {
        if (!initialized || !hasSession)
            return;

        StopRoundEnemies();
        ResetRoundBomb();

        if (defenseController != null)
            defenseController.EndRun();

        if (AchievementManager.Instance != null)
            AchievementManager.Instance.EndSession();

        autoNextStagePending = false;
        autoNextStageTime = 0f;

        Transform destination =
            activeEntrance != null &&
            activeEntrance.ExitPoint != null
                ? activeEntrance.ExitPoint
                : hubSpawnPoint;

        if (targetSpawner != null)
            targetSpawner.StopSpawning();

        ResetMemoryState();

        hasSession = false;
        hasEnded = false;
        isPaused = false;

        scoreStageCleared = false;
        lastRunCompleted = false;

        reactionState = ReactionState.None;
        trackingTarget = null;

        targetSpawner = null;
        activeEntrance = null;

        stageIndex = 0;

        Time.timeScale = 1f;
        AudioListener.pause = false;

        resultPanel.SetActive(false);
        pausePanel.SetActive(false);

        if (exitModeButton != null)
            exitModeButton.SetActive(false);

        shootingStats.ResetStats();
        scoreManager.ResetScore();

        SetModeHUD(false);

        playerShooting.ResetFeedback();

        if (crosshairUI != null)
            crosshairUI.ResetFeedback();

        ClearEntryPrompt(null);

        player.Teleport(destination);

        resumeFrame = Time.frameCount;

        ApplyCursor();
    }

    // --------------------------------------------------
    // 공통 UI 및 커서
    // --------------------------------------------------

    private void SetModeHUD(bool visible)
    {
        timeText.gameObject.SetActive(visible);
        modeStatusText.gameObject.SetActive(visible);

        trackingProgressText.gameObject.SetActive(
            visible && IsTracking
        );

        scoreManager.SetVisible(
            visible &&
            !IsReactionTime &&
            !IsMemory &&
            !IsDefense &&
            !IsRoundMode
        );
    }

    public void ShowEntryPrompt(ModeEntrance owner, string message)
    {
        if (!CanEnterZone || entryText == null)
            return;

        promptOwner = owner;

        entryText.text = message;
        entryText.gameObject.SetActive(true);
    }

    public void ClearEntryPrompt(ModeEntrance owner)
    {
        if (owner != null && owner != promptOwner)
            return;

        promptOwner = null;

        if (entryText != null)
            entryText.gameObject.SetActive(false);
    }

    public void OpenAchievements()
    {
        if (!initialized ||
            !InputReady ||
            hasSession ||
            isPaused ||
            IsAchievementsOpen ||
            IsArmoryOpen)
        {
            return;
        }

        if (achievementsPanel == null)
        {
            Debug.LogError(
                "GameManager의 Achievements Panel을 연결해 주세요.",
                this
            );

            return;
        }

        ClearEntryPrompt(null);

        achievementsPanel.transform.SetAsLastSibling();
        achievementsPanel.SetActive(true);

        ApplyCursor();
    }

    public void CloseAchievements()
    {
        if (!initialized || !IsAchievementsOpen)
            return;

        achievementsPanel.SetActive(false);

        // 창을 닫는 입력이 게임 조작에 전달되지 않도록 한다.
        resumeFrame = Time.frameCount;

        ApplyCursor();
    }

    public void OpenArmory()
    {
        if (!IsHub || IsArmoryOpen)
            return;

        if (armoryPanel == null)
        {
            Debug.LogError(
                "GameManager의 Armory Panel을 연결해 주세요.",
                this
            );

            return;
        }

        ClearEntryPrompt(null);

        armoryPanel.transform.SetAsLastSibling();
        armoryPanel.SetActive(true);

        ApplyCursor();
    }

    public void CloseArmory()
    {
        if (!initialized || !IsArmoryOpen)
            return;

        armoryPanel.SetActive(false);
        resumeFrame = Time.frameCount;

        ApplyCursor();
    }

    private void ApplyCursor()
    {
        bool locked =
            initialized &&
            !isPaused &&
            !IsAchievementsOpen &&
            !IsArmoryOpen &&
            (!hasSession || !hasEnded);

        Cursor.lockState = locked
            ? CursorLockMode.Locked
            : CursorLockMode.None;

        Cursor.visible = !locked;
    }

    private void OnApplicationFocus(bool focused)
    {
        // 일시정지 UI를 열기 전에 활성 프로그램을 확인한다.
        string foregroundProcess = GetForegroundProcessInfo();

        Debug.Log(
            "[PauseTrace] FOCUS" +
            " | focused=" + focused +
            " | clock=" + System.DateTime.Now.ToString("HH:mm:ss") +
            " | elapsed=" + Time.realtimeSinceStartup.ToString("F1") +
            " | frame=" + Time.frameCount +
            " | foregroundProcess=" + foregroundProcess,
            this
        );

        if (!focused && initialized)
        {
            if (IsArmoryOpen)
                CloseArmory();

            PauseGameWithReason("FOCUS_LOST");
        }
    }

    private void OnDestroy()
    {
        ResetRoundBomb();

        Time.timeScale = 1f;
        AudioListener.pause = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern System.IntPtr GetForegroundWindow();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(
        System.IntPtr window,
        out uint processId
    );
#endif

    private string GetForegroundProcessInfo()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        try
        {
            System.IntPtr window = GetForegroundWindow();

            if (window == System.IntPtr.Zero)
                return "UNKNOWN_NO_WINDOW";

            uint processId;

            uint threadId = GetWindowThreadProcessId(
                window,
                out processId
            );

            if (threadId == 0 || processId == 0)
                return "UNKNOWN_NO_PROCESS";

            using (System.Diagnostics.Process process =
                   System.Diagnostics.Process.GetProcessById(
                       (int)processId))
            {
                return process.ProcessName +
                       " | foregroundPid=" + processId;
            }
        }
        catch (System.Exception exception)
        {
            return "LOOKUP_FAILED_" +
                   exception.GetType().Name;
        }
#else
        return "WINDOWS_BUILD_ONLY";
#endif
    }
}