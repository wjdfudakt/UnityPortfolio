using System;
using UnityEngine;

// 도전과제 목록의 분류
// 도전과제 목록의 분류
public enum AchievementCategory
{
    Common = 0,
    Score = 1,
    TimeAttack = 2,
    ReactionTime = 3,
    Tracking = 4,
    Memory = 5,
    Defense = 6,
    Round = 7
}

// 도전과제의 등급
public enum AchievementGrade
{
    Bronze,
    Silver,
    Gold,
    Platinum
}

// 어떤 기록으로 달성 여부를 판정할지 구분한다.
public enum AchievementCondition
{
    // 공통
    CompleteAnyMode = 0,
    CompleteWithPerfectAccuracy = 1,
    TotalTargetHits = 2,
    CompleteAllModes = 3,

    // score mode
    // 기존 조건과 같은 숫자를 유지한다.
    ClearScoreStage = 4,
    ClearScoreStageWithoutForbiddenHits = 5,

    // 타임어택
    TimeAttackHits = 6,
    TimeAttackHitsWithAccuracy = 7,

    // 반응속도
    SingleReactionTime = 8,
    AverageReactionTime = 9,

    // 트래킹
    TrackingSurvivalTime = 10,
    TrackingContinuousAimTime = 11,

    // 기억력
    ClearMemoryRound = 12,
    ClearMemoryRoundWithoutOrderErrors = 13,

    // 거점 방어
    DefenseTotalEnemyKills = 14,
    DefenseTotalWins = 15,

    // 폭탄 설치 라운드 모드
    RoundTotalBombPlants = 16,
    RoundTotalEnemyKills = 17,
    RoundTotalWins = 18
}
// 도전과제 한 개의 고정 정보를 담는다.
// 진행도와 달성 여부는 AchievementManager에서 별도로 관리한다.
[Serializable]
public class AchievementData
{
    [SerializeField] private string id;
    [SerializeField] private string title;

    [SerializeField, TextArea(2, 4)]
    private string description;

    [SerializeField] private AchievementCategory category;
    [SerializeField] private AchievementGrade grade;
    [SerializeField] private AchievementCondition condition;

    [SerializeField] private float targetValue;

    // 복합 조건에 사용하는 추가 기준
    [SerializeField] private int minimumShots;
    [SerializeField] private int minimumMeasurements;
    [SerializeField] private float minimumAccuracy;

    public string Id => id;
    public string Title => title;
    public string Description => description;

    public AchievementCategory Category => category;
    public AchievementGrade Grade => grade;
    public AchievementCondition Condition => condition;

    public float TargetValue => targetValue;

    public int MinimumShots => minimumShots;
    public int MinimumMeasurements => minimumMeasurements;
    public float MinimumAccuracy => minimumAccuracy;

    // 반응속도 과제는 목표값 이하일 때 달성한다.
    // 다른 수치 과제는 목표값 이상일 때 달성한다.
    public bool IsLowerBetter =>
        condition == AchievementCondition.SingleReactionTime ||
        condition == AchievementCondition.AverageReactionTime;

    public AchievementData(
        string id,
        string title,
        string description,
        AchievementCategory category,
        AchievementGrade grade,
        AchievementCondition condition,
        float targetValue,
        int minimumShots = 0,
        int minimumMeasurements = 0,
        float minimumAccuracy = 0f)
    {
        this.id = id;
        this.title = title;
        this.description = description;

        this.category = category;
        this.grade = grade;
        this.condition = condition;

        this.targetValue = Mathf.Max(0f, targetValue);

        this.minimumShots = Mathf.Max(0, minimumShots);
        this.minimumMeasurements = Mathf.Max(
            0,
            minimumMeasurements
        );

        this.minimumAccuracy = Mathf.Clamp(
            minimumAccuracy,
            0f,
            100f
        );
    }
}