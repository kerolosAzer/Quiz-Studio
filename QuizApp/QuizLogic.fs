namespace QuizApp

open System

module QuizLogic =
    let private normalizeWhitespace (answer: string) =
        answer.Split((null: char array), StringSplitOptions.RemoveEmptyEntries)
        |> String.concat " "

    let isAnswerCorrect (question: Question) (userAnswer: string) : bool =
        let cleanUser = normalizeWhitespace userAnswer
        let cleanCorrect = normalizeWhitespace question.CorrectAnswer
        String.Equals(cleanUser, cleanCorrect, StringComparison.OrdinalIgnoreCase)

    let calculateScore (questions: Question list) (userAnswers: Map<int, string>) : int =
        questions
        |> List.sumBy (fun q ->
            match Map.tryFind q.Id userAnswers with
            | Some ans when isAnswerCorrect q ans -> q.Points
            | _ -> 0
        )

    let getMaxScore (questions: Question list) : int =
        questions |> List.sumBy (fun q -> q.Points)

    let getPercentage (result: StudentResult) =
        if result.MaxScore > 0 then 100.0 * float result.Score / float result.MaxScore else 0.0
