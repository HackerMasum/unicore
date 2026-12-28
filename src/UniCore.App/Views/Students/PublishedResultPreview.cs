using System.Globalization;
using System.Net;
using UniCore.App.Services.Users;

namespace UniCore.App.Views.Students;

internal sealed class PublishedResultPreview : ContentPage
{
    internal PublishedResultPreview(StudentHomeData student, StudentGradeItem result, string institutionHeader)
    {
        if (result.PublishedUtc is not DateTimeOffset published || result.IsPassing is not bool passed)
            throw new InvalidOperationException("Publication details unavailable.");
        var view = new Microsoft.Maui.Controls.WebView();
        var close = new Button { Text = "Close", CornerRadius = 8 };
        close.Clicked += async (_, _) => await Navigation.PopModalAsync();
        var save = new Button { Text = "Save PDF", CornerRadius = 8, IsEnabled = false,
            BackgroundColor = Color.FromArgb("#2563EB"), TextColor = Colors.White };
        var status = new Label { Text = "Preparing result...", VerticalOptions = LayoutOptions.Center };
        var bar = new Grid { ColumnSpacing = 10, ColumnDefinitions = {
            new ColumnDefinition { Width = GridLength.Star }, new ColumnDefinition { Width = GridLength.Auto },
            new ColumnDefinition { Width = GridLength.Auto } } };
        bar.Add(status, 0, 0);
        bar.Add(save, 1, 0);
        bar.Add(close, 2, 0);
        var grid = new Grid { Padding = 14, RowSpacing = 10, RowDefinitions = {
            new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = GridLength.Star } } };
        grid.Add(bar, 0, 0);
        grid.Add(view, 0, 1);
        Content = grid;
        view.Navigated += (_, e) =>
        {
#if WINDOWS
            save.IsEnabled = e.Result == WebNavigationResult.Success;
            status.Text = save.IsEnabled ? "Examination result" : "Result preview failed.";
#else
            status.Text = "PDF export is available on Windows.";
#endif
        };
#if WINDOWS
        save.Clicked += async (_, _) =>
        {
            save.IsEnabled = close.IsEnabled = false;
            string? temp = null;
            try
            {
                if (view.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.WebView2 native ||
                    native.CoreWebView2 is not { } core) throw new InvalidOperationException();
                var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (string.IsNullOrWhiteSpace(docs)) throw new IOException();
                var dir = Path.Combine(docs, "UniCore", "Results");
                Directory.CreateDirectory(dir);
                temp = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".pdf");
                if (!await core.PrintToPdfAsync(temp, null)) throw new IOException();
                var bytes = await File.ReadAllBytesAsync(temp);
                if (bytes.Length < 500 || System.Text.Encoding.ASCII.GetString(bytes, 0, 5) != "%PDF-") throw new IOException();
                var path = Path.Combine(dir, $"Result-{result.ExamDate:yyyyMMdd}-{Guid.NewGuid():N}.pdf");
                File.Move(temp, path);
                temp = null;
                status.Text = "Saved in Documents / UniCore / Results";
                if (await DisplayAlertAsync("Result saved", path, "Open", "Close"))
                    await Launcher.Default.OpenAsync(new OpenFileRequest("Examination result", new ReadOnlyFile(path)));
            }
            catch (Exception) { await DisplayAlertAsync("Result", "Check the Results folder, write permissions and WebView2 runtime.", "OK"); }
            finally
            {
                if (temp != null) { try { File.Delete(temp); } catch (Exception) { } }
                save.IsEnabled = close.IsEnabled = true;
            }
        };
#else
        save.IsVisible = false;
#endif
        static string H(string s) => WebUtility.HtmlEncode(s);
        var tag = Environment.GetEnvironmentVariable("UNICORE_RESULT_DEMO") == "1" ? "TEST COPY · " : "";
        view.Source = new HtmlWebViewSource { Html = $$"""
            <!doctype html><html><head><meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; img-src data:">
            <style>
            @page { size:A4; margin:18mm }
            body{font:15px 'Segoe UI',sans-serif;color:#14233d;margin:24px auto;max-width:710px;padding:0 12px;overflow-wrap:anywhere}
            header{border-top:6px solid #2248ae;padding-top:20px;font-weight:700;font-size:24px;color:#2248ae}
            h1{margin:28px 0 6px;font-size:32px}small{color:#485974;letter-spacing:1px}
            table{width:100%;border-collapse:collapse;margin:28px 0;table-layout:fixed}
            td,th{text-align:left;padding:12px 0;border-bottom:1px solid #dce3ed}
            th{color:#485974;width:34%;font-weight:500}strong{color:#1645ae;font-size:24px}
            footer{border-top:1px solid #aebdd2;margin-top:36px;padding-top:14px;color:#475569;font-size:12px}
            @media print{body{margin:0;padding:0}tr{break-inside:avoid} }
            </style></head><body>
            <header>{{institutionHeader}}</header><h1>Examination result</h1>
            <small>{{tag}}PUBLISHED RESULT &nbsp; / &nbsp; STUDENT COPY</small>
            <table>
            <tr><th>Student</th><td>{{H(student.Name)}}</td></tr>
            <tr><th>Student number</th><td>{{H(student.StudentNumber)}}</td></tr>
            <tr><th>Course code</th><td>{{H(result.Code)}}</td></tr>
            <tr><th>Examination</th><td>{{H(result.Title)}}</td></tr>
            <tr><th>Exam date</th><td>{{result.ExamDate.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture)}}</td></tr>
            <tr><th>Marks</th><td>{{result.Marks.ToString("0.##", CultureInfo.InvariantCulture)}} / {{result.MaximumMarks.ToString("0.##", CultureInfo.InvariantCulture)}} &nbsp; ({{result.Percentage.ToString("0.##", CultureInfo.InvariantCulture)}}%)</td></tr>
            <tr><th>Letter grade</th><td><strong>{{H(result.LetterGrade)}}</strong></td></tr>
            <tr><th>Grade point</th><td>{{result.GradePoint.ToString("0.00##", CultureInfo.InvariantCulture)}}</td></tr>
            <tr><th>Outcome</th><td>{{(passed ? "Pass" : "Fail")}}</td></tr>
            </table>
            <footer>Published {{published.UtcDateTime.ToString("dd MMM yyyy HH:mm", CultureInfo.InvariantCulture)}} UTC<br>
            This copy covers one examination. Request an official transcript from the examination office.</footer>
            </body></html>
            """ };
    }
}
