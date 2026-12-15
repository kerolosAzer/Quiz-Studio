namespace QuizApp

open System
open System.IO
open System.Text.Json
open System.Text.Json.Serialization

module Storage =
    // Existing quizzes store options as arrays. True/False has its own marker.
    type private QuestionTypeConverter() =
        inherit JsonConverter<QuestionType>()

        override _.Read(reader, _, options) =
            if reader.TokenType = JsonTokenType.String && reader.GetString() = "TrueFalse" then TrueFalse
            else
                match JsonSerializer.Deserialize<string list>(&reader, options) with
                | [] -> Written
                | choices -> MultipleChoice choices

        override _.Write(writer, questionType, options) =
            match questionType with
            | TrueFalse -> writer.WriteStringValue("TrueFalse")
            | Written -> JsonSerializer.Serialize(writer, ([]: string list), options)
            | MultipleChoice choices -> JsonSerializer.Serialize(writer, choices, options)

    let private options = JsonSerializerOptions(WriteIndented = true)
    options.Converters.Add(QuestionTypeConverter())

    let private dataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuizStudio")
    let quizzesPath = Path.Combine(dataFolder, "quizzes.json")
    let private resultsPath = Path.Combine(dataFolder, "results.json")

    let load<'T> path (defaultValue: 'T) =
        try
            let value = JsonSerializer.Deserialize<'T>(File.ReadAllText(path), options)
            if Object.ReferenceEquals(value, null) then raise (JsonException("Expected a JSON list."))
            value
        with
        | :? FileNotFoundException
        | :? DirectoryNotFoundException -> defaultValue

    let save (path: string) (value: 'T) =
        let json = JsonSerializer.Serialize(value, options)
        Directory.CreateDirectory(Path.GetDirectoryName(path)) |> ignore
        let temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp"
        try
            File.WriteAllText(temporaryPath, json)
            File.Move(temporaryPath, path, true)
        finally
            File.Delete(temporaryPath)

    let loadResults () = load resultsPath ([]: StudentResult list)

    let addResult result = save resultsPath (result :: loadResults ())
