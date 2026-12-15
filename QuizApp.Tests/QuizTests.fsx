#load "../QuizApp/Models.fs"
#load "../QuizApp/Storage.fs"
#load "../QuizApp/QuizLogic.fs"

open System.IO
open QuizApp

let check name expected actual =
    if actual <> expected then
        failwithf "%s: expected %A, got %A" name expected actual
    printfn "PASS: %s" name

let written = { Id = 1; Text = "Name the city"; Type = Written; CorrectAnswer = "New York"; Points = 3 }
let trueFalse = { Id = 2; Text = "The Earth is flat"; Type = TrueFalse; CorrectAnswer = "False"; Points = 2 }
let choice = { Id = 3; Text = "Pick a color"; Type = MultipleChoice ["Red"; "Green"]; CorrectAnswer = "Green"; Points = 4 }
let questions = [written; trueFalse; choice]

check "Exact answer" true (QuizLogic.isAnswerCorrect written "New York")
check "Case differences" true (QuizLogic.isAnswerCorrect written "new york")
check "Extra whitespace" true (QuizLogic.isAnswerCorrect written "  New   York\t")
check "Different answer" false (QuizLogic.isAnswerCorrect written "Newark")
check "Correct True/False answer" true (QuizLogic.isAnswerCorrect trueFalse "false")
check "Wrong True/False answer" false (QuizLogic.isAnswerCorrect trueFalse "True")
check "All questions correct" 9 (QuizLogic.calculateScore questions (Map.ofList [1, "NEW YORK"; 2, "False"; 3, "Green"]))
check "Only correct answers earn points" 2 (QuizLogic.calculateScore questions (Map.ofList [2, " false "; 3, "Red"]))
check "No answers earn zero points" 0 (QuizLogic.calculateScore questions Map.empty)
check "Maximum score" 9 (QuizLogic.getMaxScore questions)

let tempFile = Path.GetTempFileName()
try
    Storage.save tempFile questions
    check "All question types survive JSON reload" questions (Storage.load tempFile [])
finally
    File.Delete(tempFile)
