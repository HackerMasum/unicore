using System.Globalization;
using UniCore.App.Services.Api;
namespace UniCore.App.Views.Examinations;
public sealed record GradeRule(decimal LowerLimit,decimal UpperLimit,string LetterGrade,decimal GradePoint,bool IsPassing);
public sealed record GradePolicy(Guid Id,string Name,decimal MaximumGpa,Guid? PreviousVersionId,DateTime CreatedUtc,List<GradeRule> Rules);
public sealed class GradingApi(IAuthenticatedApiClient client)
{
    public Task<List<GradePolicy>> ListAsync()=>client.GetAsync<List<GradePolicy>>("api/grading-policies/");
    public Task<GradePolicy> SaveAsync(string name,decimal maximumGpa,Guid? previousVersionId,List<GradeRule> rules)=>client.PostAsync<GradePolicy>("api/grading-policies/",new {name,maximumGpa,previousVersionId,rules});
}
public sealed class GradingEditor : ContentView
{
    private readonly GradingApi api;
    private readonly VerticalStackLayout rules=new(){Spacing=8};
    private readonly Entry name=new(){Placeholder="Policy name"}, scale=new(){Text="4",Keyboard=Keyboard.Numeric}, marks=new(){Text="78",Keyboard=Keyboard.Numeric};
    private readonly Picker history=new(){Title="Select saved policy version"};
    private readonly Label status=new(){LineBreakMode=LineBreakMode.WordWrap};
    private readonly List<(Entry Low,Entry High,Entry Grade,Entry Point,CheckBox Pass,Grid Row)> entries=new();
    private List<GradePolicy> policies=new();
    private Guid? previous;
    private bool busy;
    private readonly Button save=new(){Text="Save new policy version",BackgroundColor=Color.FromArgb("#2563EB"),TextColor=Colors.White};
    public GradingEditor(GradingApi api)
    {
        this.api=api;
        var body=new VerticalStackLayout{Spacing=14,Padding=24};
        body.Children.Add(new Label{Text="Grading Policies",FontSize=28,FontAttributes=FontAttributes.Bold});
        body.Children.Add(new Label{Text="Examinations / Academic grading configuration",FontSize=14});
        body.Children.Add(history); history.SelectedIndexChanged+=(_,_)=>{if(history.SelectedIndex>=0&&history.SelectedIndex<policies.Count)Load(policies[history.SelectedIndex]);};
        body.Children.Add(Action("New default template",()=>Template()));
        body.Children.Add(new Label{Text="Policy name"});body.Children.Add(name);
        body.Children.Add(new Label{Text="Maximum GPA"});body.Children.Add(scale);
        var header=Columns();int i=0;foreach(var text in new[]{"Lower %","Upper %","Grade","Point","Pass","Remove"})header.Add(new Label{Text=text,FontAttributes=FontAttributes.Bold},i++);body.Children.Add(header);
        body.Children.Add(rules);body.Children.Add(Action("+ Add grading rule",()=>Add(new(0,0,"",0,false))));
        body.Children.Add(new Label{Text="Preview percentage"});body.Children.Add(marks);body.Children.Add(Action("Calculate preview",Preview));
        save.Clicked+=async (_,_)=>await SaveAsync();body.Children.Add(save);body.Children.Add(status);
        Content=new ScrollView{Content=body};Template();
    }
    private static Button Action(string text,System.Action action){var b=new Button{Text=text};b.Clicked+=(_,_)=>action();return b;}
    private static Grid Columns(){var g=new Grid{ColumnSpacing=8};for(int i=0;i<6;i++)g.ColumnDefinitions.Add(new ColumnDefinition{Width=i<4?GridLength.Star:GridLength.Auto});return g;}
    private static Entry Number(decimal n)=>new(){Text=n.ToString(CultureInfo.InvariantCulture),Keyboard=Keyboard.Numeric};
    private void Add(GradeRule r){var g=Columns();var low=Number(r.LowerLimit);var high=Number(r.UpperLimit);var grade=new Entry{Text=r.LetterGrade};var point=Number(r.GradePoint);var pass=new CheckBox{IsChecked=r.IsPassing};g.Add(low,0);g.Add(high,1);g.Add(grade,2);g.Add(point,3);g.Add(pass,4);g.Add(Action("Remove",()=>{entries.RemoveAll(x=>x.Row==g);rules.Children.Remove(g);}),5);entries.Add((low,high,grade,point,pass,g));rules.Children.Add(g);}
    private void Clear(){entries.Clear();rules.Children.Clear();}
    private void Template(){previous=null;name.Text="Standard 4.00 grading scale";scale.Text="4";Clear();foreach(var r in new GradeRule[]{new(80,100,"A+",4,true),new(75,79.99m,"A",3.75m,true),new(70,74.99m,"A-",3.5m,true),new(65,69.99m,"B+",3.25m,true),new(60,64.99m,"B",3,true),new(55,59.99m,"B-",2.75m,true),new(50,54.99m,"C+",2.5m,true),new(45,49.99m,"C",2.25m,true),new(40,44.99m,"D",2,true),new(0,39.99m,"F",0,false)})Add(r);}
    private void Load(GradePolicy p){previous=p.Id;name.Text=p.Name;scale.Text=p.MaximumGpa.ToString(CultureInfo.InvariantCulture);Clear();foreach(var r in p.Rules.OrderByDescending(x=>x.LowerLimit))Add(r);}
    private static decimal Parse(Entry e)=>ExamNumber.Read(e.Text);
    private List<GradeRule> Read()=>entries.Select(x=>new GradeRule(Parse(x.Low),Parse(x.High),x.Grade.Text??"",Parse(x.Point),x.Pass.IsChecked)).ToList();
    private void Preview(){try{var m=decimal.Round(Parse(marks),2,MidpointRounding.AwayFromZero);if(m<0||m>100)throw new ArgumentException("Percentage must be 0–100.");var r=Read().Single(x=>m>=x.LowerLimit&&m<=x.UpperLimit);status.Text=$"Preview: {r.LetterGrade} | {r.GradePoint:F2} | {(r.IsPassing?"Pass":"Fail")}";}catch(Exception ex){status.Text=ex.Message;}}
    public async Task RefreshAsync(){if(busy)return;busy=true;save.IsEnabled=false;try{policies=await api.ListAsync();history.ItemsSource=policies.Select(p=>$"{p.Name} · {p.CreatedUtc.ToLocalTime():g} | {p.Id.ToString("N")[..8]}").ToList();if(policies.Count>0){history.SelectedIndex=0;Load(policies[0]);}status.Text=policies.Count==0?"No saved policies. Save the editable template to create one.":"Select a version to edit.";}catch(Exception ex){status.Text=ex.Message;}finally{busy=false;save.IsEnabled=true;}}
    private async Task SaveAsync(){if(busy)return;busy=true;save.IsEnabled=false;try{var p=await api.SaveAsync(name.Text??"",Parse(scale),previous,Read());
        policies.Insert(0,p);
        history.ItemsSource=policies.Select(item=>$"{item.Name} | {item.CreatedUtc.ToLocalTime():g} | {item.Id.ToString("N")[..8]}").ToList();
        history.SelectedIndex=0;
        Load(p);
        status.Text="Policy version saved successfully.";}catch(Exception ex){status.Text=ex.Message;}finally{busy=false;save.IsEnabled=true;}}
}