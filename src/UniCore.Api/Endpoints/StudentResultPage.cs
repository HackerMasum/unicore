namespace UniCore.Api.Endpoints;

internal static class StudentResultPage
{
    public static IResult Show(HttpContext http)
    {
        var nonce=Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(18));
        http.Response.Headers.CacheControl="no-store";
        http.Response.Headers["Content-Security-Policy"]=$"default-src 'none'; script-src 'nonce-{nonce}'; style-src 'nonce-{nonce}'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
        return Results.Content(Html.Replace("NONCE_VALUE",nonce),"text/html; charset=utf-8");
    }
    private const string Html="""
<!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>My results | UniCore</title>
<style nonce="NONCE_VALUE">
*{box-sizing:border-box}body{margin:0;background:#f2f6fa;color:#172f49;font:16px/1.5 system-ui}
header{background:#122c46;color:white;border-bottom:4px solid #32bcab;padding:18px 6%;font-size:19px}
main{width:min(1000px,92%);margin:5vh auto}h1{letter-spacing:-1px;margin-bottom:4px}
form,article{background:white;border:1px solid #d8e2ed;border-radius:16px;padding:24px}
form{max-width:410px;margin:4vh auto}label,input{display:block;width:100%}
input,button{padding:12px;border-radius:8px;font:inherit}input{margin:6px 0 18px;border:1px solid #90a6bb}
button{background:#086c63;color:white;border:0;cursor:pointer}button:disabled{opacity:.6}
section{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,285px),1fr));gap:16px}
h2{font-size:18px;margin:0}strong{font-size:26px;color:#086c63}p{color:#425971}
</style>
<header><b>UniCore</b> &nbsp; / &nbsp; Student portal</header><main>
<h1>My results</h1><p id="status" role="status">Sign in to view your published examination results.</p>
<form id="login" method="post"><label>Email<input id="email" type="email" autocomplete="username" required></label>
<label>Password<input id="password" type="password" autocomplete="current-password" required></label>
<button id="submitBtn">View my results</button></form>
<button id="clear" hidden>Clear my results</button><p id="who"></p><section id="list"></section></main>
<script nonce="NONCE_VALUE">
const el=id=>document.getElementById(id);
const reset=()=>{el('list').replaceChildren();el('who').textContent='';el('login').reset();el('login').hidden=false;el('clear').hidden=true;el('status').textContent='Sign in to view your published examination results.'};
el('clear').onclick=reset;
window.addEventListener('pagehide',reset);
function add(parent,tag,text){const n=document.createElement(tag);n.textContent=text;parent.append(n)}
el('login').onsubmit=async e=>{
 e.preventDefault();
 if(!isSecureContext){el('status').textContent='Use localhost or HTTPS.';return}
 el('submitBtn').disabled=true;el('status').textContent='Checking your account...';
 let session;
 try{
 const login=await fetch('/api/auth/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({email:el('email').value.trim(),password:el('password').value})});
 el('password').value='';
 if(!login.ok){el('status').textContent='Sign-in failed. Check your account or try again later.';return}
 session=await login.json();
 const response=await fetch('/api/student/me/results',{headers:{Authorization:'Bearer '+session.accessToken},cache:'no-store'});
 if(!response.ok){el('status').textContent=response.status===403?'Ask the administrator to check your Student role and account link.':'Results unavailable. Try again later.';return}
 const data=await response.json();
 el('login').hidden=true;el('clear').hidden=false;
 el('who').textContent=data.name+' | '+data.studentNumber;
 el('status').textContent=data.results.length?'Published examinations: '+data.results.length:'No results published yet.';
 for(const r of data.results){
 const a=document.createElement('article');add(a,'h2',r.code+' | '+r.title);
 add(a,'p',r.examDate);add(a,'strong',r.letterGrade+' | '+(r.isPassing?'Pass':'Fail'));
 add(a,'p',r.marks+' / '+r.maximumMarks+' marks ('+r.percentage+'%)');
 add(a,'b','Grade point '+Number(r.gradePoint).toFixed(2));el('list').append(a)}
 }catch{reset();el('status').textContent='Could not load results. Please try again.'}
 finally{el('password').value='';el('submitBtn').disabled=false;
 if(session)try{await fetch('/api/auth/logout',{method:'POST',headers:{'Content-Type':'application/json',Authorization:'Bearer '+session.accessToken},body:JSON.stringify({refreshToken:session.refreshToken})})}catch{}}
};
</script></html>
""";
}
