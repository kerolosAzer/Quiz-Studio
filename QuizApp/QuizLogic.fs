namespace QuizApp

open System

module QuizLogic =
    let isAnswerCorrect (question: Question) (userAnswer: string) : bool =
        let cleanUser = userAnswer.Trim()
        let cleanCorrect = question.CorrectAnswer.Trim()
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