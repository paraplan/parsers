namespace Paraplan.Parsers.Common;

/// <summary>Form of study («форма получения образования») of a group.</summary>
public enum StudyForm
{
    Unknown,
    /// <summary>ДФПО, «дневная форма получения образования».</summary>
    FullTime,
    /// <summary>
    /// ЗФПО, «заочная форма получения образования».
    /// Includes the distance form («дистанционная»), which the Code on Education treats as a kind of part-time study.
    /// </summary>
    PartTime,
}
