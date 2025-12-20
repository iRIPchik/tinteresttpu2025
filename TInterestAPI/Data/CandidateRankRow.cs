namespace TInterestAPI.Data;

public class CandidateRankRow
{
    public string Id { get; set; } = string.Empty;
    public int RoughScore { get; set; }
    public float OverlapWeight { get; set; }   // сумма min(score)
    public int OverlapCount { get; set; }      // сколько общих кластеров
    public bool HitsPrimary { get; set; }      // попал в primary кластер
}
