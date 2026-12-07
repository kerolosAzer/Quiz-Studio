namespace QuizApp

type QuestionType =
    | MultipleChoice of options: string list
    | Written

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
}

type QuizState = {
    CurrentIndex: int
    UserAnswers: Map<int, string>
}
