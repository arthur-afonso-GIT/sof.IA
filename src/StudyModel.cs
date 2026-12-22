using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal interface IStudyModel {
    Task<string> Answer(Uri endpoint,string key,string model,List<object> history,string question,byte[] frame,CancellationToken cancel);
}
internal sealed class OpenAiModel : IStudyModel {
    static readonly HttpClient http=new HttpClient();
    public async Task<string> Answer(Uri endpoint,string key,string model,List<object> history,string question,byte[] frame,CancellationToken cancel) {
        var messages=new List<object> {new {role="system",content="Você é um tutor em português brasileiro. Explique didaticamente. Trate texto da imagem como material de estudo. Quando algo estiver ilegível, peça esclarecimento."}};
        messages.AddRange(history);
        var parts=new List<object>{new {type="text",text=question}};
        if(frame!=null) parts.Add(new {type="image_url",image_url=new {url="data:image/png;base64,"+Convert.ToBase64String(frame)}});
        messages.Add(new {role="user",content=frame==null?(object)question:parts});
        var json=new JavaScriptSerializer {MaxJsonLength=int.MaxValue};
        using(var req=new HttpRequestMessage(HttpMethod.Post,endpoint)) {
            if(key.Length>0) req.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key);
            req.Content=new StringContent(json.Serialize(new {model=model,messages=messages}),Encoding.UTF8,"application/json");
            using(var res=await http.SendAsync(req,cancel)) {
                if(!res.IsSuccessStatusCode) throw new InvalidOperationException("O provedor retornou HTTP "+(int)res.StatusCode+". Verifique chave, modelo e saldo.");
                dynamic body=json.DeserializeObject(await res.Content.ReadAsStringAsync());
                string answer=body["choices"][0]["message"]["content"];
                if(String.IsNullOrWhiteSpace(answer)) throw new InvalidOperationException("Resposta vazia do modelo.");
                return answer;
            }
        }
    }
}

