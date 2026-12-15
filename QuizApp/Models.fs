namespace QuizApp

type QuestionType =
    | MultipleChoice of options: string list
    | Written
    | TrueFalse

type Question = {
    Id: int
    Text: string
    Type: QuestionType
    CorrectAnswer: string
    Points: int
}

type Quiz = {
    Title: string
    Questions: Question list
    DurationMinutes: int
}

type QuizState = {
    CurrentIndex: int
    UserAnswers: Map<int, string>
}

type StudentResult = {
    StudentName: string
    QuizTitle: string
    Score: int
    MaxScore: int
    CompletedAt: System.DateTimeOffset
}
