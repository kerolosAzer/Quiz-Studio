namespace QuizApp

module QuestionsBank =
    let defaultDurationMinutes = 10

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

    let private defaultQuizzes = [
        { Title = "F# Basics"; Questions = sampleQuestions; DurationMinutes = 1 }
    ]

    let mutable private quizzes = defaultQuizzes
    let mutable private quizzesLoaded = false

    let loadQuizzes () =
        quizzes <- Storage.load Storage.quizzesPath defaultQuizzes
        quizzesLoaded <- true

    let private updateQuizzes updatedQuizzes =
        if not quizzesLoaded then invalidOp "The quiz file could not be loaded. Fix the file and restart Quiz Studio before saving."
        Storage.save Storage.quizzesPath updatedQuizzes
        quizzes <- updatedQuizzes

    let getQuizTitles () : string list =
        quizzes |> List.map (fun q -> q.Title)

    let findQuiz (title: string) : Quiz option =
        quizzes |> List.tryFind (fun q -> q.Title = title)

    let saveQuiz (title: string) durationMinutes (questions: Question list) =
        let newQuiz = { Title = title.Trim(); Questions = questions; DurationMinutes = durationMinutes }
        let exists = quizzes |> List.exists (fun q -> q.Title = newQuiz.Title)
        if exists then
            quizzes |> List.map (fun q -> if q.Title = newQuiz.Title then newQuiz else q) |> updateQuizzes
        else
            updateQuizzes (quizzes @ [ newQuiz ])

    let deleteQuiz (title: string) =
        quizzes |> List.filter (fun q -> q.Title <> title) |> updateQuizzes

    let mutable allQuestions : Question list = []

    let getAvailableQuizzes = getQuizTitles

    let loadQuizByName title =
        match findQuiz title with
        | Some quiz ->
            allQuestions <- quiz.Questions
            Some quiz
        | None -> None

    let clearQuestions () =
        allQuestions <- []

    let addQuestion text questionType correctAnswer points =
        let nextId = (allQuestions |> List.fold (fun highest question -> max highest question.Id) 0) + 1
        let question = {
            Id = nextId
            Text = text
            Type = questionType
            CorrectAnswer = correctAnswer
            Points = points
        }
        allQuestions <- allQuestions @ [ question ]

    let removeQuestion id =
        allQuestions <- allQuestions |> List.filter (fun question -> question.Id <> id)

    let publishQuiz title durationMinutes = saveQuiz title durationMinutes allQuestions

    let deleteQuizByName = deleteQuiz
