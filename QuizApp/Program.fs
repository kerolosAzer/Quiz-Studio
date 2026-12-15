namespace QuizApp

open System
open System.Drawing
open System.Windows.Forms

module Program =
    // ثيم الأكاديمية الحديثة (Indigo & Slate)
    let bgColor = Color.FromArgb(248, 250, 252)
    let headerColor = Color.FromArgb(30, 27, 75)
    let primaryColor = Color.FromArgb(79, 70, 229)
    let successColor = Color.FromArgb(16, 185, 129)
    let dangerColor = Color.FromArgb(239, 68, 68)
    let cardColor = Color.White
    let private trueFalseOptions = [ "True"; "False" ]

    let private withStorageError message action =
        try action ()
        with
        | :? IO.IOException
        | :? UnauthorizedAccessException
        | :? Text.Json.JsonException
        | :? InvalidOperationException as error ->
            MessageBox.Show(message + "\n\n" + error.Message, "Quiz Studio", MessageBoxButtons.OK, MessageBoxIcon.Error) |> ignore

    let private showStudentResults (owner: Form) =
        withStorageError "Could not load student results." (fun () ->
            let results = Storage.loadResults ()
            use dialog = new Form(Text = "Student Results", Width = 900, Height = 520, MinimumSize = Size(650, 350), StartPosition = FormStartPosition.CenterParent)
            let summary =
                match results with
                | [] -> "No student results yet."
                | _ -> sprintf "Attempts: %d     Average score: %.1f%%" results.Length (List.averageBy QuizLogic.getPercentage results)
            let header = new Label(Text = summary, Dock = DockStyle.Top, Height = 46, Padding = Padding(16, 0, 0, 0), TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 11.0f, FontStyle.Bold))
            let grid = new DataGridView(
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            )
            for title in [ "Student"; "Quiz"; "Score"; "Date" ] do
                grid.Columns.Add(title, title) |> ignore
            for result in results do
                grid.Rows.Add(
                    result.StudentName,
                    result.QuizTitle,
                    sprintf "%d / %d (%.0f%%)" result.Score result.MaxScore (QuizLogic.getPercentage result),
                    result.CompletedAt.LocalDateTime.ToString("g")
                ) |> ignore
            dialog.Controls.Add(grid)
            dialog.Controls.Add(header)
            dialog.ShowDialog(owner) |> ignore
        )

    let promptInstructorPassword () : bool =
        let passDialog = new Form(
            Text = "Instructor Access",
            Width = 400,
            Height = 210,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = Color.White
        )
        let lbl = new Label(Text = "Enter Instructor Password:", Location = Point(30, 25), AutoSize = true, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), ForeColor = headerColor)
        let txt = new TextBox(Location = Point(30, 58), Width = 325, PasswordChar = '●', Font = new Font("Segoe UI", 12.0f))
        let btn = new Button(
            Text = "Verify & Enter",
            Location = Point(215, 108),
            Width = 140,
            Height = 38,
            BackColor = headerColor,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10.0f, FontStyle.Bold),
            Cursor = Cursors.Hand
        )
        let mutable authorized = false
        btn.Click.Add(fun _ ->
            if txt.Text = "admin123" then
                authorized <- true
                passDialog.Close()
            else
                MessageBox.Show("Access Denied: Invalid password.", "Authentication Failed", MessageBoxButtons.OK, MessageBoxIcon.Error) |> ignore
                txt.Clear()
                txt.Focus() |> ignore
        )
        passDialog.AcceptButton <- btn
        passDialog.Controls.Add(lbl)
        passDialog.Controls.Add(txt)
        passDialog.Controls.Add(btn)
        passDialog.ShowDialog() |> ignore
        authorized

    [<STAThread>]
    [<EntryPoint>]
    let main _ =
        Application.EnableVisualStyles()
        Application.SetCompatibleTextRenderingDefault(false)
        withStorageError "Could not load the saved quizzes." QuestionsBank.loadQuizzes

        let mutable state : QuizState = { CurrentIndex = 0; UserAnswers = Map.empty }
        let mutable studentName = "Student"
        let mutable currentQuizTitle = ""

        let form = new Form(
            Text = "Quiz Studio",
            Width = 1200,
            Height = 820,
            MinimumSize = Size(1060, 740),
            WindowState = FormWindowState.Maximized,
            StartPosition = FormStartPosition.CenterScreen,
            BackColor = bgColor
        )

        let headerPanel = new Panel(
            Dock = DockStyle.Top,
            Height = 75,
            BackColor = headerColor
        )

        let appTitleLabel = new Label(
            Text = "Quiz Studio",
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 18.0f, FontStyle.Bold),
            Location = Point(45, 20),
            AutoSize = true
        )

        let homeBtn = new Button(
            Text = "Exit to Home",
            ForeColor = Color.White,
            BackColor = Color.FromArgb(49, 46, 129),
            Font = new Font("Segoe UI", 10.0f, FontStyle.Bold),
            Width = 130,
            Height = 38,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Visible = false
        )
        homeBtn.FlatAppearance.BorderColor <- Color.FromArgb(99, 102, 241)

        headerPanel.Controls.Add(appTitleLabel)
        headerPanel.Controls.Add(homeBtn)
        headerPanel.Resize.Add(fun _ ->
            homeBtn.Location <- Point(headerPanel.ClientSize.Width - 175, 18)
        )
        form.Controls.Add(headerPanel)

        let workspacePanel = new Panel(
            Dock = DockStyle.Fill,
            BackColor = bgColor,
            AutoScroll = true
        )
        form.Controls.Add(workspacePanel)
        workspacePanel.BringToFront()

        let centerControl (ctrl: Control) =
            let x = max 20 ((workspacePanel.ClientSize.Width - ctrl.Width) / 2)
            let y = max 25 ((workspacePanel.ClientSize.Height - ctrl.Height) / 2)
            ctrl.Location <- Point(x, y)

        let mutable navigateToWelcome = fun () -> ()
        let mutable navigateToInstructor = fun () -> ()
        let mutable navigateToStudentQuiz = fun (_: int) -> ()
        let mutable navigateToResults = fun () -> ()

        use quizTimer = new Timer(Interval = 250)
        let mutable updateCountdown = ignore
        quizTimer.Tick.Add(fun _ -> updateCountdown ())

        let stopQuizTimer () =
            quizTimer.Stop()
            updateCountdown <- ignore

        homeBtn.Click.Add(fun _ -> navigateToWelcome ())

        // ==========================================
        // 1. شاشة البداية (Welcome Screen)
        // ==========================================
        navigateToWelcome <- fun () ->
            stopQuizTimer ()
            workspacePanel.Controls.Clear()
            homeBtn.Visible <- false

            let container = new Panel(
                Width = 940,
                Height = 540,
                BackColor = bgColor
            )
            workspacePanel.Controls.Add(container)
            centerControl container
            workspacePanel.Resize.Add(fun _ -> centerControl container)

            let welcomeTitle = new Label(
                Text = "Welcome to Quiz Studio",
                Font = new Font("Segoe UI", 26.0f, FontStyle.Bold),
                ForeColor = headerColor,
                Location = Point(0, 5),
                Width = 940,
                Height = 55,
                TextAlign = ContentAlignment.MiddleCenter
            )

            let welcomeSub = new Label(
                Text = "Select your portal to begin",
                Font = new Font("Segoe UI", 12.5f),
                ForeColor = Color.DimGray,
                Location = Point(0, 65),
                Width = 940,
                Height = 30,
                TextAlign = ContentAlignment.MiddleCenter
            )

            // كارت الطالب (يكتب اسمه + يختار الكويز الخاص بمادته من القائمة)
            let studentCard = new Panel(
                Location = Point(30, 115),
                Width = 420,
                Height = 390,
                BackColor = cardColor,
                BorderStyle = BorderStyle.FixedSingle
            )
            let stTitle = new Label(Text = "Student Portal", Font = new Font("Segoe UI", 18.0f, FontStyle.Bold), ForeColor = primaryColor, Location = Point(35, 25), AutoSize = true)
            let stDesc = new Label(Text = "Enter your full name and select your assigned quiz from the list below.", Font = new Font("Segoe UI", 10.0f), ForeColor = Color.DimGray, Location = Point(35, 68), Width = 350, Height = 45)

            let nameLbl = new Label(Text = "Student Name:", Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = headerColor, Location = Point(35, 125), AutoSize = true)
            let nameBox = new TextBox(Location = Point(35, 148), Width = 350, Font = new Font("Segoe UI", 11.5f), PlaceholderText = "Enter your full name...")

            let selectQuizLbl = new Label(Text = "Select Available Quiz:", Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = headerColor, Location = Point(35, 198), AutoSize = true)
            let quizCombo = new ComboBox(Location = Point(35, 222), Width = 350, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 11.0f))

            let availableQuizzes = QuestionsBank.getAvailableQuizzes ()
            for qName in availableQuizzes do
                quizCombo.Items.Add(qName) |> ignore
            if quizCombo.Items.Count > 0 then
                quizCombo.SelectedIndex <- 0

            let stBtn = new Button(
                Text = "Start Selected Quiz  ➔",
                Location = Point(35, 290),
                Width = 350,
                Height = 52,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                BackColor = primaryColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            )
            stBtn.Click.Add(fun _ ->
                if String.IsNullOrWhiteSpace(nameBox.Text) then
                    MessageBox.Show("Please enter your name before starting.", "Name Required", MessageBoxButtons.OK, MessageBoxIcon.Warning) |> ignore
                elif quizCombo.SelectedIndex < 0 then
                    MessageBox.Show("No quizzes are published yet. Please ask your instructor to publish a quiz.", "No Quizzes Available", MessageBoxButtons.OK, MessageBoxIcon.Information) |> ignore
                else
                    let chosenQuiz = quizCombo.SelectedItem.ToString()
                    match QuestionsBank.loadQuizByName chosenQuiz with
                    | Some quiz ->
                        studentName <- nameBox.Text.Trim()
                        currentQuizTitle <- chosenQuiz
                        state <- { CurrentIndex = 0; UserAnswers = Map.empty }
                        navigateToStudentQuiz quiz.DurationMinutes
                    | None ->
                        MessageBox.Show("Could not load the selected quiz.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error) |> ignore
            )
            studentCard.Controls.Add(stTitle)
            studentCard.Controls.Add(stDesc)
            studentCard.Controls.Add(nameLbl)
            studentCard.Controls.Add(nameBox)
            studentCard.Controls.Add(selectQuizLbl)
            studentCard.Controls.Add(quizCombo)
            studentCard.Controls.Add(stBtn)

            // كارت المدرس
            let teacherCard = new Panel(
                Location = Point(490, 115),
                Width = 420,
                Height = 390,
                BackColor = cardColor,
                BorderStyle = BorderStyle.FixedSingle
            )
            let trTitle = new Label(Text = "Instructor Portal", Font = new Font("Segoe UI", 18.0f, FontStyle.Bold), ForeColor = headerColor, Location = Point(35, 25), AutoSize = true)
            let trDesc = new Label(Text = "Create multiple quizzes for different courses or groups, manage questions, and publish them to the student portal.", Font = new Font("Segoe UI", 10.5f), ForeColor = Color.DimGray, Location = Point(35, 75), Width = 350, Height = 100)
            let trBtn = new Button(
                Text = "Manage Quizzes  ➔",
                Location = Point(35, 290),
                Width = 350,
                Height = 52,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                BackColor = headerColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            )
            trBtn.Click.Add(fun _ ->
                if promptInstructorPassword () then
                    QuestionsBank.clearQuestions ()
                    navigateToInstructor ()
            )
            teacherCard.Controls.Add(trTitle)
            teacherCard.Controls.Add(trDesc)
            teacherCard.Controls.Add(trBtn)

            container.Controls.Add(welcomeTitle)
            container.Controls.Add(welcomeSub)
            container.Controls.Add(studentCard)
            container.Controls.Add(teacherCard)

        // ==========================================
        // 2. شاشة المدرس (إنشاء ونشر كويزات متعددة)
        // ==========================================
        navigateToInstructor <- fun () ->
            workspacePanel.Controls.Clear()
            homeBtn.Visible <- true

            let mainCard = new Panel(
                Width = 1100,
                Height = 680,
                BackColor = cardColor,
                BorderStyle = BorderStyle.FixedSingle
            )
            workspacePanel.Controls.Add(mainCard)
            centerControl mainCard
            workspacePanel.Resize.Add(fun _ -> centerControl mainCard)

            let formTitle = new Label(Text = "Add Question", Font = new Font("Segoe UI", 16.0f, FontStyle.Bold), ForeColor = headerColor, Location = Point(35, 22), AutoSize = true)

            let typeLabel = new Label(Text = "Question Format:", Location = Point(35, 68), AutoSize = true, Font = new Font("Segoe UI", 10.0f, FontStyle.Bold))
            let typeCombo = new ComboBox(Location = Point(35, 92), Width = 480, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 11.0f))
            typeCombo.Items.Add("Multiple Choice (4 Options)") |> ignore
            typeCombo.Items.Add("Written Answer") |> ignore
            typeCombo.Items.Add("True / False") |> ignore
            typeCombo.SelectedIndex <- 0

            let qTextLabel = new Label(Text = "Question Text:", Location = Point(35, 135), AutoSize = true, Font = new Font("Segoe UI", 10.0f, FontStyle.Bold))
            let qTextBox = new TextBox(Location = Point(35, 159), Width = 480, Height = 65, Multiline = true, Font = new Font("Segoe UI", 11.0f))

            let mcqPanel = new Panel(Location = Point(35, 235), Width = 480, Height = 210)
            let mcqHeader = new Label(Text = "Enter Options & Select the Correct Answer:", Location = Point(0, 0), AutoSize = true, Font = new Font("Segoe UI", 10.0f, FontStyle.Bold), ForeColor = primaryColor)
            mcqPanel.Controls.Add(mcqHeader)

            let optionRadios = Array.init 4 (fun i ->
                new RadioButton(
                    Text = "✓ Correct",
                    Location = Point(385, 32 + i * 44),
                    Width = 95,
                    Height = 32,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                    ForeColor = successColor,
                    Checked = (i = 0),
                    Cursor = Cursors.Hand
                )
            )
            let optionBoxes = Array.init 4 (fun i ->
                new TextBox(
                    Location = Point(0, 32 + i * 44),
                    Width = 375,
                    Font = new Font("Segoe UI", 11.0f),
                    PlaceholderText = sprintf "Option %c" (char (65 + i))
                )
            )
            for i in 0 .. 3 do
                mcqPanel.Controls.Add(optionBoxes.[i])
                mcqPanel.Controls.Add(optionRadios.[i])

            let writtenPanel = new Panel(Location = Point(35, 235), Width = 480, Height = 120, Visible = false)
            let writtenLbl = new Label(Text = "Model Correct Answer:", Location = Point(0, 5), AutoSize = true, Font = new Font("Segoe UI", 10.0f, FontStyle.Bold), ForeColor = successColor)
            let writtenAnsBox = new TextBox(Location = Point(0, 32), Width = 480, Font = new Font("Segoe UI", 11.5f), PlaceholderText = "Type the expected correct answer...")
            writtenPanel.Controls.Add(writtenLbl)
            writtenPanel.Controls.Add(writtenAnsBox)

            let trueFalsePanel = new Panel(Location = Point(35, 235), Width = 480, Height = 120, Visible = false)
            let trueFalseLabel = new Label(Text = "Correct Answer:", Location = Point(0, 5), AutoSize = true, Font = new Font("Segoe UI", 10.0f, FontStyle.Bold), ForeColor = successColor)
            let trueFalseInput = new ComboBox(Location = Point(0, 32), Width = 230, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 11.0f))
            for option in trueFalseOptions do trueFalseInput.Items.Add(option) |> ignore
            trueFalseInput.SelectedIndex <- 0
            trueFalsePanel.Controls.Add(trueFalseLabel)
            trueFalsePanel.Controls.Add(trueFalseInput)

            let ptsLabel = new Label(Text = "Points:", Location = Point(35, 460), AutoSize = true, Font = new Font("Segoe UI", 10.0f, FontStyle.Bold))
            let ptsInput = new NumericUpDown(Location = Point(100, 457), Width = 90, Minimum = 1M, Maximum = 50M, Value = 2M, Font = new Font("Segoe UI", 11.0f))

            let addBtn = new Button(
                Text = "+ Add Question to List",
                Location = Point(35, 510),
                Width = 480,
                Height = 48,
                Font = new Font("Segoe UI", 11.0f, FontStyle.Bold),
                BackColor = primaryColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            )

            // القسم الأيمن: إدارة الكويزات واسم الكويز
            let listTitle = new Label(Text = "Quiz Builder & Library", Font = new Font("Segoe UI", 16.0f, FontStyle.Bold), ForeColor = headerColor, Location = Point(575, 22), AutoSize = true)

            let existingLbl = new Label(Text = "Load Existing Quiz to Edit (Optional):", Location = Point(575, 65), AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = Color.DimGray)
            let existingCombo = new ComboBox(Location = Point(575, 88), Width = 350, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 10.5f))
            let deleteQuizBtn = new Button(
                Text = "Delete Quiz",
                Location = Point(935, 87),
                Width = 130,
                Height = 31,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
                BackColor = Color.FromArgb(254, 226, 226),
                ForeColor = dangerColor,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            )

            let quizTitleLbl = new Label(Text = "Quiz Title (e.g. CS101 - Midterm):", Location = Point(575, 132), AutoSize = true, Font = new Font("Segoe UI", 10.0f, FontStyle.Bold), ForeColor = primaryColor)
            let quizTitleBox = new TextBox(Location = Point(575, 156), Width = 330, Font = new Font("Segoe UI", 11.5f), PlaceholderText = "Enter unique quiz name...")
            let durationLabel = new Label(Text = "Duration (minutes):", Location = Point(925, 132), AutoSize = true, Font = new Font("Segoe UI", 10.0f, FontStyle.Bold), ForeColor = primaryColor)
            let durationInput = new NumericUpDown(Location = Point(925, 156), Width = 140, Minimum = 1M, Maximum = 180M, Value = decimal QuestionsBank.defaultDurationMinutes, Font = new Font("Segoe UI", 11.5f))

            let questionsListBox = new ListBox(Location = Point(575, 200), Width = 490, Height = 295, Font = new Font("Segoe UI", 10.5f))

            let deleteQBtn = new Button(
                Text = "Remove Selected Question",
                Location = Point(575, 505),
                Width = 210,
                Height = 36,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                BackColor = Color.FromArgb(254, 226, 226),
                ForeColor = dangerColor,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            )

            let newQuizBtn = new Button(
                Text = "Start New Blank Quiz",
                Location = Point(885, 505),
                Width = 180,
                Height = 36,
                Font = new Font("Segoe UI", 9.5f),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = headerColor,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            )

            let publishBtn = new Button(
                Text = "Publish Quiz to Student Portal  ✓",
                Location = Point(575, 560),
                Width = 490,
                Height = 54,
                Font = new Font("Segoe UI", 12.0f, FontStyle.Bold),
                BackColor = successColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            )

            let resultsBtn = new Button(Text = "View Student Results", Location = Point(575, 623), Width = 490, Height = 38, BackColor = headerColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold))
            resultsBtn.Click.Add(fun _ -> showStudentResults form)

            let refreshQuizzesDropdown () =
                existingCombo.Items.Clear()
                for qName in QuestionsBank.getAvailableQuizzes () do
                    existingCombo.Items.Add(qName) |> ignore

            let refreshList () =
                questionsListBox.Items.Clear()
                QuestionsBank.allQuestions |> List.iteri (fun idx q ->
                    let kind =
                        match q.Type with
                        | MultipleChoice _ -> "MCQ"
                        | Written -> "Written"
                        | TrueFalse -> "True / False"
                    questionsListBox.Items.Add(sprintf "%d. [%s • %d pts] %s  (Ans: %s)" (idx + 1) kind q.Points q.Text q.CorrectAnswer) |> ignore
                )
                publishBtn.Enabled <- not (List.isEmpty QuestionsBank.allQuestions)

            existingCombo.SelectedIndexChanged.Add(fun _ ->
                if existingCombo.SelectedIndex >= 0 then
                    let selectedName = existingCombo.SelectedItem.ToString()
                    match QuestionsBank.loadQuizByName selectedName with
                    | Some quiz ->
                        quizTitleBox.Text <- selectedName
                        durationInput.Value <- decimal quiz.DurationMinutes
                        refreshList ()
                    | None -> ()
            )

            deleteQuizBtn.Click.Add(fun _ ->
                if existingCombo.SelectedIndex >= 0 then
                    let selectedName = existingCombo.SelectedItem.ToString()
                    withStorageError "Could not delete the quiz." (fun () ->
                        QuestionsBank.deleteQuizByName selectedName
                        QuestionsBank.clearQuestions ()
                        quizTitleBox.Clear()
                        durationInput.Value <- decimal QuestionsBank.defaultDurationMinutes
                        refreshQuizzesDropdown ()
                        refreshList ()
                        MessageBox.Show(sprintf "Quiz '%s' deleted." selectedName, "Deleted", MessageBoxButtons.OK, MessageBoxIcon.Information) |> ignore
                    )
            )

            typeCombo.SelectedIndexChanged.Add(fun _ ->
                mcqPanel.Visible <- typeCombo.SelectedIndex = 0
                writtenPanel.Visible <- typeCombo.SelectedIndex = 1
                trueFalsePanel.Visible <- typeCombo.SelectedIndex = 2
            )

            addBtn.Click.Add(fun _ ->
                let qText = qTextBox.Text.Trim()
                let pts = int ptsInput.Value

                if String.IsNullOrWhiteSpace(qText) then
                    MessageBox.Show("Please write the question text first.", "Missing Question", MessageBoxButtons.OK, MessageBoxIcon.Warning) |> ignore
                elif typeCombo.SelectedIndex = 0 then
                    let enteredPairs =
                        [| for i in 0 .. 3 -> (optionBoxes.[i].Text.Trim(), optionRadios.[i].Checked) |]
                        |> Array.filter (fun (txt, _) -> not (String.IsNullOrWhiteSpace(txt)))

                    let selectedCorrect = enteredPairs |> Array.tryFind (fun (_, isChecked) -> isChecked)

                    if enteredPairs.Length < 2 then
                        MessageBox.Show("Please fill in at least 2 options.", "Incomplete Options", MessageBoxButtons.OK, MessageBoxIcon.Warning) |> ignore
                    elif selectedCorrect.IsNone then
                        MessageBox.Show("Please check the '✓ Correct' circle next to a filled option.", "Select Correct Answer", MessageBoxButtons.OK, MessageBoxIcon.Warning) |> ignore
                    else
                        let opts = enteredPairs |> Array.map fst |> Array.toList
                        let correctAns = fst selectedCorrect.Value
                        QuestionsBank.addQuestion qText (MultipleChoice opts) correctAns pts
                        qTextBox.Clear()
                        for box in optionBoxes do box.Clear()
                        optionRadios.[0].Checked <- true
                        refreshList ()
                elif typeCombo.SelectedIndex = 2 then
                    QuestionsBank.addQuestion qText TrueFalse trueFalseInput.Text pts
                    qTextBox.Clear()
                    refreshList ()
                else
                    let ansText = writtenAnsBox.Text.Trim()
                    if String.IsNullOrWhiteSpace(ansText) then
                        MessageBox.Show("Please write the correct answer.", "Missing Answer", MessageBoxButtons.OK, MessageBoxIcon.Warning) |> ignore
                    else
                        QuestionsBank.addQuestion qText Written ansText pts
                        qTextBox.Clear()
                        writtenAnsBox.Clear()
                        refreshList ()
            )

            deleteQBtn.Click.Add(fun _ ->
                let idx = questionsListBox.SelectedIndex
                if idx >= 0 && idx < QuestionsBank.allQuestions.Length then
                    QuestionsBank.removeQuestion QuestionsBank.allQuestions.[idx].Id
                    refreshList ()
            )

            newQuizBtn.Click.Add(fun _ ->
                QuestionsBank.clearQuestions ()
                quizTitleBox.Clear()
                durationInput.Value <- decimal QuestionsBank.defaultDurationMinutes
                existingCombo.SelectedIndex <- -1
                refreshList ()
            )

            publishBtn.Click.Add(fun _ ->
                let title = quizTitleBox.Text.Trim()
                if String.IsNullOrWhiteSpace(title) then
                    MessageBox.Show("Please enter a Quiz Title (e.g. Math Quiz 1) before publishing.", "Title Required", MessageBoxButtons.OK, MessageBoxIcon.Warning) |> ignore
                    quizTitleBox.Focus() |> ignore
                else
                    withStorageError "Could not publish the quiz." (fun () ->
                        QuestionsBank.publishQuiz title (int durationInput.Value)
                        refreshQuizzesDropdown ()
                        MessageBox.Show(sprintf "Quiz '%s' is now live! Students can select it from the Student Portal." title, "Published Successfully", MessageBoxButtons.OK, MessageBoxIcon.Information) |> ignore
                    )
            )

            mainCard.Controls.Add(formTitle)
            mainCard.Controls.Add(typeLabel)
            mainCard.Controls.Add(typeCombo)
            mainCard.Controls.Add(qTextLabel)
            mainCard.Controls.Add(qTextBox)
            mainCard.Controls.Add(mcqPanel)
            mainCard.Controls.Add(writtenPanel)
            mainCard.Controls.Add(trueFalsePanel)
            mainCard.Controls.Add(ptsLabel)
            mainCard.Controls.Add(ptsInput)
            mainCard.Controls.Add(addBtn)
            mainCard.Controls.Add(listTitle)
            mainCard.Controls.Add(existingLbl)
            mainCard.Controls.Add(existingCombo)
            mainCard.Controls.Add(deleteQuizBtn)
            mainCard.Controls.Add(quizTitleLbl)
            mainCard.Controls.Add(quizTitleBox)
            mainCard.Controls.Add(durationLabel)
            mainCard.Controls.Add(durationInput)
            mainCard.Controls.Add(questionsListBox)
            mainCard.Controls.Add(deleteQBtn)
            mainCard.Controls.Add(newQuizBtn)
            mainCard.Controls.Add(publishBtn)
            mainCard.Controls.Add(resultsBtn)

            refreshQuizzesDropdown ()
            refreshList ()

        // ==========================================
        // 3. شاشة الطالب (أداء الامتحان المختار)
        // ==========================================
        navigateToStudentQuiz <- fun durationMinutes ->
            workspacePanel.Controls.Clear()
            homeBtn.Visible <- true

            let quizCard = new Panel(
                Width = 920,
                Height = 580,
                BackColor = cardColor,
                BorderStyle = BorderStyle.FixedSingle
            )
            workspacePanel.Controls.Add(quizCard)
            centerControl quizCard
            workspacePanel.Resize.Add(fun _ -> centerControl quizCard)

            let studentBadge = new Label(
                Text = sprintf "Candidate: %s   |   Quiz: %s" studentName currentQuizTitle,
                Location = Point(45, 25),
                Width = 550,
                Height = 25,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = primaryColor
            )

            let progressLabel = new Label(
                Location = Point(610, 25),
                Width = 265,
                Height = 25,
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = Color.DimGray
            )

            let progressBar = new ProgressBar(
                Location = Point(45, 58),
                Width = 830,
                Height = 14,
                Minimum = 0,
                Maximum = QuestionsBank.allQuestions.Length
            )

            let questionLabel = new Label(
                Location = Point(45, 92),
                Width = 830,
                Height = 85,
                Font = new Font("Segoe UI", 15.5f, FontStyle.Bold),
                ForeColor = headerColor
            )

            let optionsPanel = new Panel(
                Location = Point(45, 190),
                Width = 830,
                Height = 275,
                AutoScroll = true
            )

            let prevButton = new Button(
                Text = "← Previous",
                Location = Point(565, 495),
                Width = 140,
                Height = 46,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                BackColor = Color.FromArgb(241, 245, 249),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            )

            let timerLabel = new Label(Location = Point(45, 507), AutoSize = true, Font = new Font("Segoe UI", 12.0f, FontStyle.Bold), ForeColor = headerColor)

            let nextButton = new Button(
                Text = "Next →",
                Location = Point(725, 495),
                Width = 150,
                Height = 46,
                Font = new Font("Segoe UI", 11.0f, FontStyle.Bold),
                BackColor = primaryColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            )

            quizCard.Controls.Add(studentBadge)
            quizCard.Controls.Add(progressLabel)
            quizCard.Controls.Add(progressBar)
            quizCard.Controls.Add(questionLabel)
            quizCard.Controls.Add(optionsPanel)
            quizCard.Controls.Add(prevButton)
            quizCard.Controls.Add(timerLabel)
            quizCard.Controls.Add(nextButton)

            let getCurrentInput () : string option =
                let currentQ = QuestionsBank.allQuestions.[state.CurrentIndex]
                match currentQ.Type with
                | TrueFalse
                | MultipleChoice _ ->
                    optionsPanel.Controls |> Seq.cast<Control> |> Seq.tryPick (function :? RadioButton as rb when rb.Checked -> Some rb.Text | _ -> None)
                | Written ->
                    optionsPanel.Controls |> Seq.cast<Control> |> Seq.tryPick (function :? TextBox as tb when not (String.IsNullOrWhiteSpace(tb.Text)) -> Some tb.Text | _ -> None)

            let saveCurrentAnswer () =
                let currentQ = QuestionsBank.allQuestions.[state.CurrentIndex]
                match getCurrentInput () with
                | Some ans -> state <- { state with UserAnswers = Map.add currentQ.Id ans state.UserAnswers }
                | None -> state <- { state with UserAnswers = Map.remove currentQ.Id state.UserAnswers }

            let submitQuiz () =
                saveCurrentAnswer ()
                navigateToResults ()

            let renderQuestion () =
                let questions = QuestionsBank.allQuestions
                optionsPanel.Controls.Clear()
                let currentQ = questions.[state.CurrentIndex]
                let savedAnswer = Map.tryFind currentQ.Id state.UserAnswers

                progressLabel.Text <- sprintf "Question %d of %d  •  %d Points" (state.CurrentIndex + 1) questions.Length currentQ.Points
                progressBar.Value <- state.CurrentIndex + 1
                questionLabel.Text <- currentQ.Text

                let renderOptions options =
                    options |> List.iteri (fun idx opt ->
                        let rb = new RadioButton(
                            Text = opt,
                            Top = idx * 56,
                            Left = 10,
                            Width = 790,
                            Height = 46,
                            Font = new Font("Segoe UI", 12.5f),
                            Checked = (savedAnswer = Some opt),
                            Cursor = Cursors.Hand
                        )
                        optionsPanel.Controls.Add(rb)
                    )

                match currentQ.Type with
                | MultipleChoice options -> renderOptions options
                | TrueFalse -> renderOptions trueFalseOptions
                | Written ->
                    let hintLabel = new Label(Text = "Type your answer below:", Top = 10, Left = 10, Width = 400, Height = 28, Font = new Font("Segoe UI", 11.0f), ForeColor = Color.Gray)
                    let tb = new TextBox(Top = 48, Left = 10, Width = 780, Height = 45, Font = new Font("Segoe UI", 13.5f), Text = (defaultArg savedAnswer ""))
                    optionsPanel.Controls.Add(hintLabel)
                    optionsPanel.Controls.Add(tb)

                prevButton.Enabled <- state.CurrentIndex > 0
                nextButton.Text <- if state.CurrentIndex = questions.Length - 1 then "Submit Exam ✓" else "Next →"
                nextButton.BackColor <- if state.CurrentIndex = questions.Length - 1 then successColor else primaryColor

            prevButton.Click.Add(fun _ ->
                saveCurrentAnswer ()
                if state.CurrentIndex > 0 then
                    state <- { state with CurrentIndex = state.CurrentIndex - 1 }
                    renderQuestion ()
            )

            nextButton.Click.Add(fun _ ->
                if state.CurrentIndex < QuestionsBank.allQuestions.Length - 1 then
                    saveCurrentAnswer ()
                    state <- { state with CurrentIndex = state.CurrentIndex + 1 }
                    renderQuestion ()
                else
                    submitQuiz ()
            )

            renderQuestion ()
            let elapsed = System.Diagnostics.Stopwatch.StartNew()
            updateCountdown <- fun () ->
                let secondsLeft = max 0 (int (Math.Ceiling(float (durationMinutes * 60) - elapsed.Elapsed.TotalSeconds)))
                timerLabel.Text <- sprintf "Time left: %02d:%02d" (secondsLeft / 60) (secondsLeft % 60)
                if secondsLeft = 0 then submitQuiz ()
            updateCountdown ()
            quizTimer.Start()

        // ==========================================
        // 4. شاشة النتيجة النهائية
        // ==========================================
        navigateToResults <- fun () ->
            stopQuizTimer ()
            workspacePanel.Controls.Clear()
            homeBtn.Visible <- true

            let questions = QuestionsBank.allQuestions
            let result = {
                StudentName = studentName
                QuizTitle = currentQuizTitle
                Score = QuizLogic.calculateScore questions state.UserAnswers
                MaxScore = QuizLogic.getMaxScore questions
                CompletedAt = DateTimeOffset.Now
            }
            let percentage = QuizLogic.getPercentage result

            let resultCard = new Panel(Width = 920, Height = 620, BackColor = cardColor, BorderStyle = BorderStyle.FixedSingle)
            workspacePanel.Controls.Add(resultCard)
            centerControl resultCard
            workspacePanel.Resize.Add(fun _ -> centerControl resultCard)

            let scoreBanner = new Panel(
                Location = Point(35, 30),
                Width = 850,
                Height = 120,
                BackColor = (if percentage >= 50.0 then Color.FromArgb(236, 253, 245) else Color.FromArgb(254, 242, 242))
            )

            let scoreTitle = new Label(
                Text = sprintf "%s — %s Score: %d / %d  (%.0f%%)" studentName currentQuizTitle result.Score result.MaxScore percentage,
                Location = Point(25, 22),
                AutoSize = true,
                Font = new Font("Segoe UI", 17.5f, FontStyle.Bold),
                ForeColor = (if percentage >= 50.0 then successColor else dangerColor)
            )

            let statusMsg = new Label(
                Text = (if percentage >= 50.0 then "Congratulations! You passed the exam." else "Exam completed. Review the model answers below."),
                Location = Point(27, 68),
                AutoSize = true,
                Font = new Font("Segoe UI", 11.5f),
                ForeColor = headerColor
            )

            scoreBanner.Controls.Add(scoreTitle)
            scoreBanner.Controls.Add(statusMsg)

            let reviewTitle = new Label(Text = "Detailed Performance Review:", Location = Point(35, 168), AutoSize = true, Font = new Font("Segoe UI", 13.0f, FontStyle.Bold), ForeColor = headerColor)
            let reviewPanel = new Panel(Location = Point(35, 205), Width = 850, Height = 325, AutoScroll = true, BorderStyle = BorderStyle.FixedSingle)

            let mutable yPos = 15
            questions |> List.iteri (fun idx q ->
                let userAns = defaultArg (Map.tryFind q.Id state.UserAnswers) "(No Answer)"
                let isCorrect = QuizLogic.isAnswerCorrect q userAns

                let itemLabel = new Label(
                    Text = sprintf "Q%d: %s\nYour Answer: %s   |   Correct Answer: %s" (idx + 1) q.Text userAns q.CorrectAnswer,
                    Location = Point(20, yPos),
                    Width = 790,
                    Height = 56,
                    Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                    ForeColor = (if isCorrect then successColor else dangerColor)
                )
                reviewPanel.Controls.Add(itemLabel)
                yPos <- yPos + 64
            )

            let finishBtn = new Button(
                Text = "Done & Return Home",
                Location = Point(35, 550),
                Width = 220,
                Height = 46,
                Font = new Font("Segoe UI", 11.0f, FontStyle.Bold),
                BackColor = headerColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            )
            finishBtn.Click.Add(fun _ -> navigateToWelcome ())

            resultCard.Controls.Add(scoreBanner)
            resultCard.Controls.Add(reviewTitle)
            resultCard.Controls.Add(reviewPanel)
            resultCard.Controls.Add(finishBtn)
            withStorageError "Could not save this result to the student history." (fun () -> Storage.addResult result)

        navigateToWelcome ()
        Application.Run(form)
        0
