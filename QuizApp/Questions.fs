namespace QuizApp

module QuestionsBank =
    let private sampleQuestions = [
        {
            Id = 1
            Text = "Which keyword is used to bind a value in F#?"
            Type = MultipleChoice [ "var"; "let"; "dim"; "const" ]
            CorrectAnswer = "let"
            Points = 2
        }
        {
            Id = 2
            Text = "What symbol is used for the forward pipe operator in F#?"
            Type = MultipleChoice [ "->"; "=>"; "|>"; "::" ]
            CorrectAnswer = "|>"
            Points = 2
        }
        {
            Id = 3
            Text = "Write the keyword used to define a recursive function in F#:"
            Type = Written
            CorrectAnswer = "rec"
            Points = 3
        }
    ]

    let mutable quizzes : Quiz list = [
        { Title = "F# Basics"; Questions = sampleQuestions }
    ]

    let getQuizTitles () : string list =
        quizzes |> List.map (fun q -> q.Title)

    let findQuiz (title: string) : Quiz option =
        quizzes |> List.tryFind (fun q -> q.Title = title)

    let saveQuiz (title: string) (questions: Question list) =
        let newQuiz = { Title = title.Trim(); Questions = questions }
        let exists = quizzes |> List.exists (fun q -> q.Title = newQuiz.Title)
        if exists then
            quizzes <- quizzes |> List.map (fun q -> if q.Title = newQuiz.Title then newQuiz else q)
        else
            quizzes <- quizzes @ [ newQuiz ]

    let deleteQuiz (title: string) =
        quizzes <- quizzes |> List.filter (fun q -> q.Title <> title)