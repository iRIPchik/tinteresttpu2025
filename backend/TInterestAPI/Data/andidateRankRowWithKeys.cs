using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;

[Keyless]
public sealed class CandidateRankRowWithKeys : CandidateRankRow
{
    public int qh { get; set; }
    public int hp { get; set; }
}
