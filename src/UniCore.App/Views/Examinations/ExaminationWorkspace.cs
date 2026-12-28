using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using UniCore.App.Services.Api;
using UniCore.App.Services.Attendance;
using UniCore.App.Models.Attendance;
namespace UniCore.App.Views.Examinations;
public sealed class ExaminationWorkspace : ContentView
{
    public sealed record Exam(Guid Id,Guid CourseId,string Title,string Batch,DateOnly ExamDate,decimal MaximumMarks,bool IsPublished,int Revision)
    {
        public string? CourseCode { get; init; }
    }

    private static string DescribeExam(Exam e)
    {
        var code = string.IsNullOrWhiteSpace(e.CourseCode) ? e.CourseId.ToString("N")[..8] : e.CourseCode;
        return $"{code} | {e.Batch} | {e.ExamDate:yyyy-MM-dd} | {e.Title} | {(e.IsPublished ? "Published" : "Draft")} | {e.Id.ToString("N")[..8]}";
    }
    public sealed record Mark(Guid StudentId,decimal Marks);
    public sealed record Detail(Exam Exam,List<Mark> Marks);
    public sealed record Saved(int Revision);
    private readonly GradingEditor grading;
    private readonly VerticalStackLayout body=new(){Spacing=12,Padding=20};
    private readonly Label status=new(){LineBreakMode=LineBreakMode.WordWrap};
    private readonly ContentView host=new();
    private bool busy;
    private IAuthenticatedApiClient Client => Handler!.MauiContext!.Services.GetRequiredService<IAuthenticatedApiClient>();
    private AttendanceApi Attendance => Handler!.MauiContext!.Services.GetRequiredService<AttendanceApi>();
    public ExaminationWorkspace(GradingEditor grading)
    {
        this.grading=grading;
        var nav=new HorizontalStackLayout{Spacing=8};
        nav.Children.Add(ButtonFor("Examinations",ListAsync));
        nav.Children.Add(ButtonFor("Create examination",CreateAsync));
        nav.Children.Add(ButtonFor("Admit cards", AdmitAsync));
        nav.Children.Add(ButtonFor("Results preview",ResultsAsync));
        nav.Children.Add(ButtonFor("Publication",PublicationAsync));
        nav.Children.Add(ButtonFor("GPA / CGPA",GpaAsync));
        nav.Children.Add(ButtonFor("Grading policies",async()=>{if(grading.Parent is ContentView previousHost)previousHost.Content=null;host.Content=grading;await grading.RefreshAsync();}));
        var layout=new Grid{Padding=16,RowSpacing=12};
        layout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        layout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        layout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        layout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Star});
        layout.Add(new Label{Text="Examinations & Results",FontSize=26,FontAttributes=FontAttributes.Bold},0,0);
        layout.Add(new ScrollView{Orientation=ScrollOrientation.Horizontal,Content=nav},0,1);layout.Add(status,0,2);layout.Add(host,0,3);Content=layout;
        host.Content=new ScrollView{Content=body};
        body.Children.Add(new Label{Text="Select Examinations to load records, or Create examination to begin."});
    }
    private Button ButtonFor(string text,Func<Task> action){var b=new Button{Text=text};b.Clicked+=async(_,_)=>{if(busy)return;busy=true;status.Text="";try{await action();}catch(Exception ex){status.Text=ex.Message;}finally{busy=false;}};return b;}
        public sealed record GpaChoice(Guid Id, Guid CourseId, int Term, string Code, decimal Credits,
        string Title, DateOnly ExamDate, string Letter, decimal Point, bool Passed, decimal Scale);
    public sealed record GpaReport(string StudentNumber, List<GpaChoice> Options, List<string> Lines);

    public sealed record Card(Guid Id, string Title, string Batch, DateOnly ExamDate,
        string CourseCode, string CourseName, string StudentNumber, string FullName);

    private async Task AdmitAsync()
    {
        Reset();
        var exams = (await Client.GetAsync<List<Exam>>("api/examinations/"))
            .Where(e => !e.IsPublished && !string.IsNullOrWhiteSpace(e.Batch)).ToList();
        body.Children.Add(new Label { Text = "Examination admit card", FontSize = 22, FontAttributes = FontAttributes.Bold });
        if (exams.Count == 0) { status.Text = "No unpublished examinations with a batch."; return; }
        body.Children.Add(new Label { Text = "Check eligibility before signing. Only course roster and batch are checked here. Time and venue appear on this copy only." });
        var picker = new Picker { Title = "Select examination", ItemsSource = exams.Select(DescribeExam).ToList() };
        var number = new Entry { Placeholder = "Exact student number" };
        var time = new Entry { Placeholder = "Exam time (optional)", MaxLength = 35 };
        var venue = new Entry { Placeholder = "Venue (optional)", MaxLength = 70 };
        body.Children.Add(picker);
        body.Children.Add(number);
        body.Children.Add(time);
        body.Children.Add(venue);
        picker.SelectedIndexChanged += (_, _) => { time.Text = venue.Text = string.Empty; };
        body.Children.Add(ButtonFor("Preview admit card", async () =>
        {
            if (picker.SelectedIndex < 0 || string.IsNullOrWhiteSpace(number.Text))
                throw new ArgumentException("Select an examination and enter the student number.");
            var exam = exams[picker.SelectedIndex];
            var studentNumber = number.Text.Trim();
            var when = time.Text?.Trim() ?? "";
            var whereText = venue.Text?.Trim() ?? "";
            var card = await Client.PostAsync<Card>($"api/examinations/{exam.Id}/admit-card", new { studentNumber });
            if (card.Id != exam.Id || card.StudentNumber != studentNumber || card.Title != exam.Title ||
                card.Batch != exam.Batch || card.ExamDate != exam.ExamDate || picker.SelectedIndex < 0 ||
                exams[picker.SelectedIndex] != exam || number.Text?.Trim() != studentNumber)
                throw new ArgumentException("Selection changed. Reload Admit cards.");
            await Navigation.PushModalAsync(new AdmitPreview(card, when, whereText, await InstitutionProfile.Header(this)));
        }));
    }

    private Task GpaAsync()
    {
        Reset();
        body.Children.Add(new Label { Text="GPA & CGPA preview", FontSize=22, FontAttributes=FontAttributes.Bold });
        body.Children.Add(new Label { Text="Admin preview only. Uses published grades and current credits for active courses. Select one final result per course. Failed courses count toward attempted credits." });
        var number = new Entry { Placeholder="Student number" };
        var choices = new VerticalStackLayout { Spacing=10 };
        var output = new VerticalStackLayout { Spacing=8 };
        body.Children.Add(number);
        number.TextChanged += (_,_) => { choices.Children.Clear(); output.Children.Clear(); };
        body.Children.Add(ButtonFor("Find published grades",async () =>
        {
            choices.Children.Clear();
            output.Children.Clear();
            string key = number.Text?.Trim() ?? "";
            if (key.Length == 0) throw new ArgumentException("Enter the student number.");
            var report = await Client.PostAsync<GpaReport>("api/gpa/preview",new {studentNumber=key,selected=Array.Empty<Guid>()});
            if (number.Text?.Trim()!=key) return;
            if (report.Options.Count==0) { status.Text="No published grades for active credit courses."; return; }
            var fields = new List<(Picker Field,List<GpaChoice> Items)>();
            foreach (var group in report.Options.GroupBy(x=>x.CourseId))
            {
                var items=group.ToList();
                var first=items[0];
                choices.Children.Add(new Label {Text=$"Semester {first.Term}  |  {first.Code}  |  {first.Credits:0.##} credits",FontAttributes=FontAttributes.Bold});
                var picker=new Picker {Title="Choose final result", ItemsSource=new[]{"Skip this course"}.Concat(
                    items.Select(x=>$"{x.Title} | {x.ExamDate:yyyy-MM-dd} | {x.Letter} ({x.Point:F2}/{x.Scale:0.##}) | {(x.Passed?"Pass":"Fail")}")).ToList(),SelectedIndex=0};
                picker.SelectedIndexChanged += (_,_)=>output.Children.Clear();
                fields.Add((picker,items));
                choices.Children.Add(picker);
            }
            Guid[] Selected() => fields.Where(x=>x.Field.SelectedIndex>0)
                .Select(x=>x.Items[x.Field.SelectedIndex-1].Id).ToArray();
            choices.Children.Add(ButtonFor("Calculate preview",async () =>
            {
                output.Children.Clear();
                var ids=Selected();
                if(ids.Length==0) throw new ArgumentException("Choose at least one final result.");
                var result=await Client.PostAsync<GpaReport>("api/gpa/preview",new {studentNumber=key,selected=ids});
                if(number.Text?.Trim()!=key || !ids.SequenceEqual(Selected())) return;
                if(!report.Options.SequenceEqual(result.Options)) throw new ArgumentException("Results changed. Reload the student.");
                foreach(var line in result.Lines) output.Children.Add(new Label { Text=line,FontSize=17,FontAttributes=FontAttributes.Bold });
            }));
        }));
        body.Children.Add(choices);
        body.Children.Add(output);
        return Task.CompletedTask;
    }

    private void Reset(){host.Content=null;if(body.Parent is ScrollView s)s.Content=null;body.Children.Clear();host.Content=new ScrollView{Content=body};}
    public sealed record ResultRow(string StudentNumber,string FullName,decimal? Marks,decimal? Percentage,string? LetterGrade,decimal? GradePoint,bool? IsPassing);
    public sealed record ResultPreview(string Title,decimal MaximumMarks,string PolicyName,Guid PolicyId,int Revision,List<ResultRow> Rows,int ExcludedSavedMarks);
    public sealed record PublicationReceipt(Guid Id,DateTime PublishedUtc,int Revision);
    public sealed record PublicationRecord(Guid Id,Guid ExaminationId,Guid PolicyId,int Revision,DateTime PublishedUtc,string PublishedBy,string SnapshotJson);
    private async Task PublicationAsync(){
        var exams=await Client.GetAsync<List<Exam>>("api/examinations/");
        var policies=await Client.GetAsync<List<GradePolicy>>("api/grading-policies/");
        Reset();
        body.Children.Add(new Label{Text="Result publication",FontSize=24,FontAttributes=FontAttributes.Bold});
        body.Children.Add(new Label{Text="Review the course, batch, date and policy. Publication locks the marks."});
        var exam=new Picker{Title="Select examination",ItemsSource=exams.Select(e=>DescribeExam(e)).ToList()};
        var policy=new Picker{Title="Select grading policy version",ItemsSource=policies.Select(p=>$"{p.Name} | {p.CreatedUtc.ToLocalTime():g} | {p.Id.ToString()[..8]}").ToList()};
        body.Children.Add(exam);body.Children.Add(policy);
        var output=new VerticalStackLayout{Spacing=8};
        exam.SelectedIndexChanged+=(_,_)=>output.Children.Clear();
        policy.SelectedIndexChanged+=(_,_)=>output.Children.Clear();
        body.Children.Add(ButtonFor("Review for publication",async()=>{
            if(exam.SelectedIndex<0||policy.SelectedIndex<0)throw new ArgumentException("Select examination and policy.");
            var selected=exams[exam.SelectedIndex];var selectedPolicy=policies[policy.SelectedIndex];
            output.Children.Clear();
            if(selected.IsPublished)throw new ArgumentException("Already published. Use View published result.");
            var result=await Client.GetAsync<ResultPreview>($"api/examinations/{selected.Id}/result-preview/{selectedPolicy.Id}");
            if(exam.SelectedIndex<0||policy.SelectedIndex<0||exams[exam.SelectedIndex].Id!=selected.Id||policies[policy.SelectedIndex].Id!=selectedPolicy.Id)return;
            output.Children.Add(new Label { Text=DescribeExam(selected), FontAttributes=FontAttributes.Bold });
            output.Children.Add(new Label{Text=$"{result.Title} | {result.PolicyName} | Revision {result.Revision}",FontAttributes=FontAttributes.Bold});
            output.Children.Add(new Label{Text=$"Students: {result.Rows.Count} | Graded: {result.Rows.Count(r=>r.Marks.HasValue)} | Pass: {result.Rows.Count(r=>r.IsPassing==true)} | Fail: {result.Rows.Count(r=>r.IsPassing==false)}"});
            foreach(var r in result.Rows)output.Children.Add(new Label{Text=$"{r.StudentNumber} | {r.FullName} | {r.Marks?.ToString()??"Not entered"} | {r.LetterGrade??"Ungraded"} | {r.GradePoint?.ToString("F2")??"-"}"});
            if(result.Rows.Count==0||result.ExcludedSavedMarks!=0||result.Rows.Any(r=>!r.Marks.HasValue)){
                output.Children.Add(new Label{Text="Publication blocked: incomplete or mismatched roster."});return;
            }
            output.Children.Add(ButtonFor("Publish and lock results",async()=>{
                if(exam.SelectedIndex<0||policy.SelectedIndex<0||exams[exam.SelectedIndex].Id!=selected.Id||policies[policy.SelectedIndex].Id!=selectedPolicy.Id)throw new ArgumentException("Selection changed. Review again.");
                var page=Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault(w=>w.Page!=null)?.Page ?? throw new InvalidOperationException("No active page.");
                if(!await page.DisplayAlertAsync("Confirm publication",$"{DescribeExam(selected)}\nExam ID {selected.Id}\nPolicy {result.PolicyName} ({selectedPolicy.Id.ToString("N")[..8]})\nStudents {result.Rows.Count} | Revision {result.Revision}\nPublish and lock these marks?","Publish","Cancel"))return;
                await Client.PostAsync<PublicationReceipt>($"api/examinations/{selected.Id}/publish",new{policyId=selectedPolicy.Id,revision=result.Revision});
                await PublicationAsync();status.Text="Results published and locked. Select the examination to view its snapshot.";
            }));
        }));
        body.Children.Add(ButtonFor("View published result",async()=>{
            if(exam.SelectedIndex<0)throw new ArgumentException("Select examination.");
            var selected=exams[exam.SelectedIndex];output.Children.Clear();
            if(!selected.IsPublished)throw new ArgumentException("Examination is not published.");
            var record=await Client.GetAsync<PublicationRecord>($"api/examinations/{selected.Id}/published-result");
            if(exam.SelectedIndex<0||exams[exam.SelectedIndex].Id!=selected.Id)return;
            using var doc=System.Text.Json.JsonDocument.Parse(record.SnapshotJson);
            var root=doc.RootElement;
            output.Children.Add(new Label{Text=$"PUBLISHED | {root.GetProperty("Title").GetString()}",FontSize=20,FontAttributes=FontAttributes.Bold});
            output.Children.Add(new Label{Text=$"Policy: {root.GetProperty("PolicyName").GetString()} ({record.PolicyId})\nPublished: {record.PublishedUtc.ToLocalTime():g}\nAdministrator ID: {record.PublishedBy}\nRevision: {record.Revision}"});
            foreach(var r in root.GetProperty("Rows").EnumerateArray())output.Children.Add(new Label{Text=$"{r.GetProperty("StudentNumber").GetString()} | {r.GetProperty("FullName").GetString()} | {r.GetProperty("Marks")} | {r.GetProperty("LetterGrade").GetString()} | {r.GetProperty("GradePoint")} | {(r.GetProperty("IsPassing").GetBoolean()?"Pass":"Fail")}"});
        }));
        body.Children.Add(output);
    }
    private async Task ResultsAsync(){
        var exams=(await Client.GetAsync<List<Exam>>("api/examinations/")).Where(e=>!e.IsPublished).ToList();
        var policies=await Client.GetAsync<List<GradePolicy>>("api/grading-policies/");
        Reset();
        body.Children.Add(new Label{Text="Result preview (unpublished)",FontSize=22});
        var exam=new Picker{Title="Select examination",ItemsSource=exams.Select(e=>DescribeExam(e)).ToList()};
        var policy=new Picker{Title="Select grading policy version",ItemsSource=policies.Select(p=>$"{p.Name} | {p.CreatedUtc.ToLocalTime():g} | {p.Id.ToString()[..8]}").ToList()};
        body.Children.Add(exam);body.Children.Add(policy);
        var output=new VerticalStackLayout{Spacing=8};
        int version=0;
        void InvalidatePreview() { version++; output.Children.Clear(); }
        exam.SelectedIndexChanged+=(_,_)=>InvalidatePreview();
        policy.SelectedIndexChanged+=(_,_)=>InvalidatePreview();
        if(exams.Count==0)status.Text="No draft examinations. Use Publication to view locked results.";
        body.Children.Add(ButtonFor("Calculate result preview",async()=>{
            if(exam.SelectedIndex<0||policy.SelectedIndex<0)throw new ArgumentException("Select an examination and saved grading policy.");
            output.Children.Clear();
            var requestedVersion=version;
            var selected=exams[exam.SelectedIndex];
            var result=await Client.GetAsync<ResultPreview>($"api/examinations/{selected.Id}/result-preview/{policies[policy.SelectedIndex].Id}");
            if(version!=requestedVersion)return;
            output.Children.Add(new Label { Text=DescribeExam(selected) });
            output.Children.Add(new Label{Text=$"{result.Title} | {result.PolicyName} | Revision {result.Revision}",FontAttributes=FontAttributes.Bold});
            output.Children.Add(new Label{Text=$"Graded: {result.Rows.Count(r=>r.Marks.HasValue)} / {result.Rows.Count} | Pass: {result.Rows.Count(r=>r.IsPassing==true)} | Fail: {result.Rows.Count(r=>r.IsPassing==false)}"});
            if(result.ExcludedSavedMarks>0)output.Children.Add(new Label{Text=$"Warning: {result.ExcludedSavedMarks} saved marks outside current verified roster are excluded from preview."});
            foreach(var r in result.Rows)output.Children.Add(new Label{Text=$"{r.StudentNumber} — {r.FullName} | {(r.Marks.HasValue?$"{r.Marks}/{result.MaximumMarks} | {r.Percentage:F2}% | {r.LetterGrade} | {r.GradePoint:F2} | {(r.IsPassing==true?"Pass":"Fail")}":"Not entered")}"});
        }));
        body.Children.Add(output);
        if(policies.Count==0)status.Text="Save a grading policy first.";
    }
    private async Task ListAsync(){var exams=await Client.GetAsync<List<Exam>>("api/examinations/");Reset();body.Children.Add(new Label{Text=$"{exams.Count} examinations",FontSize=20});foreach(var e in exams){body.Children.Add(ButtonFor(DescribeExam(e),()=>MarksAsync(e.Id)));}}
    private async Task CreateAsync(){var courses=await Attendance.GetOptionsAsync();Reset();var course=new Picker{Title="Select course",ItemsSource=courses.Select(c=>$"{c.Code} - {c.Name} | {c.Program} | Semester {c.SemesterNumber}").ToList()};var batch=new Picker{Title="Select verified batch"};var title=new Entry{Placeholder="Examination title"};var max=new Entry{Placeholder="Maximum marks",Text="100",Keyboard=Keyboard.Numeric};var date=new DatePicker{Date=DateTime.Today};var batches=new List<string>();Guid? loaded=null;body.Children.Add(course);body.Children.Add(ButtonFor("Load batches",async()=>{if(course.SelectedIndex<0)throw new ArgumentException("Select a course.");var id=courses[course.SelectedIndex].Id;var roster=await Attendance.GetRosterAsync(id);batches=roster.Students.Where(x=>!x.LegacyProgramLabel&&!string.IsNullOrWhiteSpace(x.Batch)).Select(x=>x.Batch!).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x).ToList();batch.ItemsSource=batches;batch.SelectedIndex=-1;loaded=id;status.Text=$"{batches.Count} verified batches";}));body.Children.Add(batch);body.Children.Add(title);body.Children.Add(date);body.Children.Add(max);body.Children.Add(ButtonFor("Create examination",async()=>{if(course.SelectedIndex<0||loaded!=courses[course.SelectedIndex].Id||batch.SelectedIndex<0||date.Date is not DateTime d)throw new ArgumentException("Select course, load batches, select batch and date.");var e=await Client.PostAsync<Exam>("api/examinations/",new{courseId=loaded.Value,title=title.Text??"",batch=batches[batch.SelectedIndex],examDate=DateOnly.FromDateTime(d),maximumMarks=ExamNumber.Read(max.Text)});await MarksAsync(e.Id);status.Text="Examination created.";}));}
    private async Task MarksAsync(Guid id){var detail=await Client.GetAsync<Detail>($"api/examinations/{id}");var e=detail.Exam;var roster=await Attendance.GetRosterAsync(e.CourseId);var existing=detail.Marks.ToDictionary(x=>x.StudentId,x=>x.Marks);Reset();body.Children.Add(new Label{Text=$"{e.Title} | {e.Batch} | Maximum {e.MaximumMarks}",FontSize=20});var entries=new List<(Guid Id,Entry Field)>();foreach(var s in roster.Students.Where(x=>!x.LegacyProgramLabel&&string.Equals(x.Batch,e.Batch,StringComparison.OrdinalIgnoreCase)).OrderBy(x=>x.StudentNumber)){var row=new Grid{ColumnSpacing=12};row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Star});row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(130)});var field=new Entry{Placeholder="Not entered",Keyboard=Keyboard.Numeric,IsEnabled=!e.IsPublished,Text=existing.TryGetValue(s.Id,out var m)?m.ToString(CultureInfo.InvariantCulture):null};row.Add(new Label{Text=$"{s.StudentNumber} — {s.FullName}",VerticalOptions=LayoutOptions.Center},0);row.Add(field,1);body.Children.Add(row);entries.Add((s.Id,field));}if(existing.Keys.Except(entries.Select(x=>x.Id)).Any())body.Children.Add(new Label{Text="Some saved marks belong to students outside the current verified roster; they are preserved."});if(!e.IsPublished)body.Children.Add(ButtonFor("Save entered marks",async()=>{if(entries.Any(x=>existing.ContainsKey(x.Id)&&string.IsNullOrWhiteSpace(x.Field.Text)))throw new ArgumentException("A saved score was cleared. Restore it or enter a correction. Enter 0 only for an actual zero score.");var marks=entries.Where(x=>!string.IsNullOrWhiteSpace(x.Field.Text)).Select(x=>new Mark(x.Id,ExamNumber.Read(x.Field.Text))).ToArray();if(marks.Length==0||marks.Any(x=>x.Marks<0||x.Marks>e.MaximumMarks||decimal.Round(x.Marks,2)!=x.Marks))throw new ArgumentException("Enter valid marks within the maximum, up to two decimals.");await Client.PutAsync<Saved>($"api/examinations/{id}/marks",new{revision=e.Revision,marks});await MarksAsync(id);status.Text="Marks saved. Blank fields do not delete existing marks.";}));}
}