namespace Module.Answers.Responses;

/// <summary>
/// SQL pieces of the <c>…/questions/{questionId}:responsesV2</c> endpoints: one question's answer out of a record's
/// <c>Answers</c> JSON. Every piece reads the question from the <c>@questionId</c> parameter.
/// </summary>
public static class QuestionResponsesSql
{
    /// <summary>True when the record answered the question.</summary>
    public static string Answered(string answersColumn) =>
        $"""
         EXISTS (SELECT 1
                 FROM JSONB_ARRAY_ELEMENTS(COALESCE({answersColumn}, '[]'::JSONB)) QA
                 WHERE QA ->> 'QuestionId' = @questionId::TEXT)
         """;

    /// <summary>The record's answer to the question, as a JSON array of (at most) one answer.</summary>
    public static string Answers(string answersColumn) =>
        $"""
         (SELECT COALESCE(JSONB_AGG(QA), '[]'::JSONB)
          FROM JSONB_ARRAY_ELEMENTS(COALESCE({answersColumn}, '[]'::JSONB)) QA
          WHERE QA ->> 'QuestionId' = @questionId::TEXT)
         """;

    /// <summary>The list's order: newest first, ties by id so pages never overlap.</summary>
    public static string OrderBy(string idColumn) => $@"s.""TimeSubmitted"" DESC, {idColumn}";
}
