using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

internal sealed class StudyWindow : Window {
    [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
    [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h,int id);
    readonly StackPanel panel=new StackPanel { Margin=new Thickness(16) };
    readonly ComboBox profiles=new ComboBox(); readonly TextBox profileName=new TextBox(), endpoint=new TextBox(); readonly Dictionary<string,string[]> saved=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
    readonly ComboBox windows=new ComboBox();
    readonly CheckBox screen=new CheckBox { Content="Enviar imagem da janela ao provedor nesta pergunta" };
    readonly CheckBox aloud=new CheckBox { Content="Ler resposta em voz alta" };
    readonly PasswordBox secret=new PasswordBox();
    readonly TextBox model=new TextBox { Text="gpt-4o-mini" }, question=new TextBox();
    readonly TextBox transcript=new TextBox {IsReadOnly=true,TextWrapping=TextWrapping.Wrap,MinHeight=85};
    readonly TextBlock status=new TextBlock {TextWrapping=TextWrapping.Wrap};
    readonly List<object> memory=new List<object>();
    readonly IStudyModel provider=new OpenAiModel();
    readonly string keyFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"sof.IA","api.bin");
    CancellationTokenSource active;
    SpeechRecognitionEngine listener;
    SpeechSynthesizer speaker;
    IntPtr handle;
    [STAThread] static void Main() { new Application().Run(new StudyWindow()); }
    void Label(string s) { panel.Children.Add(new TextBlock {Text=s,Margin=new Thickness(0,8,0,3)}); }
    void Button(string s,Action action) {
        var b=new Button {Content=s,Padding=new Thickness(6,4,6,4),Margin=new Thickness(0,3,0,1)};
        b.Click+=(o,e)=>action(); panel.Children.Add(b);
    }
    StudyWindow() {
        Title="sof.IA · Assistente de estudos"; Width=390; Height=610; MinWidth=315; MinHeight=220; Topmost=true;
        Background=Brushes.WhiteSmoke; Content=new ScrollViewer {Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        Label("Janela de estudo"); panel.Children.Add(windows); Button("Atualizar janelas",Refresh);
        panel.Children.Add(screen); panel.Children.Add(aloud);
        Label("Pergunta escrita (opcional)"); panel.Children.Add(question);
        Button("Enviar pergunta escrita",()=>Begin(false)); Button("Falar ou interromper · Ctrl+Alt+Espaço",Toggle);
        panel.Children.Add(status); Label("Conversa"); panel.Children.Add(transcript);
        Button("Nova sessão",()=>{Stop();memory.Clear();transcript.Clear();status.Text="Nova sessão.";});
        Label("Perfil de IA"); panel.Children.Insert(0,profiles);
        profiles.SelectionChanged+=(o,e)=>{var name=profiles.SelectedItem as string;if(name==null)return;
            var data=saved[name];profileName.Text=name;endpoint.Text=data[0];model.Text=data[1];secret.Password=data[2];};
        Button("Novo perfil",()=>{profiles.SelectedIndex=-1;profileName.Clear();endpoint.Clear();model.Clear();secret.Clear();profileName.Focus();});
        Label("Nome do perfil");panel.Children.Add(profileName);
        Label("URL completa da API compatível com Chat Completions");panel.Children.Add(endpoint);
        endpoint.TextChanged+=(o,e)=>secret.Clear();
        Label("Modelo");panel.Children.Add(model);Label("Chave de API (opcional para servidor local)");panel.Children.Add(secret);
        Button("Salvar perfil",()=>{try {
            string name=profileName.Text.Trim();
            if(name.Length==0 || model.Text.Trim().Length==0)throw new InvalidOperationException("Informe nome e modelo.");
            var data=new[]{Destination().AbsoluteUri,model.Text.Trim(),secret.Password};
            var updated=new Dictionary<string,string[]>(saved,StringComparer.OrdinalIgnoreCase);updated[name]=data;
            string json=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(updated);
            Directory.CreateDirectory(Path.GetDirectoryName(keyFile));
            string path=keyFile+".profiles",temp=path+Guid.NewGuid().ToString("N");
            File.WriteAllBytes(temp,ProtectedData.Protect(Encoding.UTF8.GetBytes(json),null,DataProtectionScope.CurrentUser));
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            saved[name]=data;profiles.ItemsSource=saved.Keys.ToArray();profiles.SelectedItem=name;status.Text="Perfil salvo.";
        } catch(Exception ex){status.Text=ex.Message;}});
        Label("Opacidade"); var opacity=new Slider {Minimum=.45,Maximum=1,Value=1}; opacity.ValueChanged+=(o,e)=>Opacity=e.NewValue;panel.Children.Add(opacity);
        SourceInitialized+=(o,e)=>{handle=new WindowInteropHelper(this).Handle;HwndSource.FromHwnd(handle).AddHook(Hook);Refresh();
            status.Text=RegisterHotKey(handle,1,0x4003,0x20)?"Pronto.":"Atalho ocupado. Use o botão Falar.";
            try {saved["OpenAI"]=new[]{"https://api.openai.com/v1/chat/completions","gpt-4o-mini",""}; if(File.Exists(keyFile+".profiles")){var json=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(keyFile+".profiles"),null,DataProtectionScope.CurrentUser)); foreach(var item in new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,string[]>>(json))saved[item.Key]=item.Value;} else if(File.Exists(keyFile))saved["OpenAI"][2]=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(keyFile),null,DataProtectionScope.CurrentUser));}
            catch(Exception){status.Text="Falha ao carregar configurações.";} profiles.ItemsSource=saved.Keys.ToArray();profiles.SelectedIndex=0;
        };
        Closed+=(o,e)=>{UnregisterHotKey(handle,1);Stop();if(speaker!=null)speaker.Dispose();};
    }
    Uri Destination(){Uri url;if(!Uri.TryCreate(endpoint.Text.Trim(),UriKind.Absolute,out url) || !(url.Scheme=="https" || (url.Scheme=="http" && url.IsLoopback)))throw new InvalidOperationException("Use HTTPS ou HTTP em localhost.");return url;}
    void Refresh(){windows.ItemsSource=WindowContext.List(handle);windows.SelectedIndex=-1;}
    IntPtr Hook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){if(msg==0x312 && w.ToInt32()==1){handled=true;Toggle();}return IntPtr.Zero;}
    void Toggle(){if(active!=null || (speaker!=null && speaker.State!=SynthesizerState.Ready))Stop();else Begin(true);}
    void Stop(){if(active!=null)active.Cancel();if(listener!=null)listener.RecognizeAsyncCancel();if(speaker!=null)speaker.SpeakAsyncCancelAll();status.Text="Interrompido.";}
    async Task<string> Listen(CancellationToken token){
        var info=SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(r=>r.Culture.Name.Equals("pt-BR",StringComparison.OrdinalIgnoreCase));
        if(info==null)throw new InvalidOperationException("Reconhecedor de fala pt-BR indisponível. Use a pergunta escrita.");
        using(var engine=new SpeechRecognitionEngine(info)){
            listener=engine;
            try {
                var result=new TaskCompletionSource<string>();
                engine.LoadGrammar(new DictationGrammar());engine.SetInputToDefaultAudioDevice();
                engine.InitialSilenceTimeout=TimeSpan.FromSeconds(8);engine.EndSilenceTimeout=TimeSpan.FromMilliseconds(800);
                engine.RecognizeCompleted+=(o,e)=>{if(e.Cancelled)result.TrySetCanceled();else if(e.Error!=null)result.TrySetException(e.Error);else result.TrySetResult(e.Result==null?"":e.Result.Text);};
                token.ThrowIfCancellationRequested();status.Text="Ouvindo a pergunta…";engine.RecognizeAsync(RecognizeMode.Single);
                return await result.Task;
            } finally {listener=null;}
        }
    }
    async void Begin(bool voice){
        if(active!=null)return;
        var turn=new CancellationTokenSource(); active=turn;
        try {
            if(speaker!=null)speaker.SpeakAsyncCancelAll();
            string key=secret.Password.Trim(), selectedModel=model.Text.Trim(), prompt=question.Text.Trim();
            Uri destination=Destination(); if(selectedModel.Length==0)throw new InvalidOperationException("Informe o modelo.");
            if(!voice && prompt.Length==0)throw new InvalidOperationException("Escreva uma pergunta.");
            byte[] frame=null;
            if(screen.IsChecked==true){
                var target=windows.SelectedItem as WindowContext.Target;
                if(target==null)throw new InvalidOperationException("Selecione a janela de estudo.");
                status.Text="Capturando a janela selecionada…";
                frame=await Task.Run(()=>WindowContext.Freeze(target),turn.Token);
            }
            turn.Token.ThrowIfCancellationRequested();
            if(voice)prompt=await Listen(turn.Token);
            turn.Token.ThrowIfCancellationRequested();
            if(String.IsNullOrWhiteSpace(prompt))throw new InvalidOperationException("Nenhuma pergunta reconhecida.");
            status.Text="Consultando "+destination.Host+" · "+selectedModel;
            string answer=await provider.Answer(destination,key,selectedModel,new List<object>(memory),prompt,frame,turn.Token);
            turn.Token.ThrowIfCancellationRequested();
            memory.Add(new {role="user",content=prompt});memory.Add(new {role="assistant",content=answer});
            if(memory.Count>20)memory.RemoveRange(0,2);
            transcript.AppendText(prompt+Environment.NewLine+answer+Environment.NewLine+Environment.NewLine);transcript.ScrollToEnd();
            status.Text="Resposta recebida.";
            if(aloud.IsChecked==true){
                if(speaker==null)speaker=new SpeechSynthesizer();
                var pt=speaker.GetInstalledVoices().FirstOrDefault(v=>v.Enabled && v.VoiceInfo.Culture.Name=="pt-BR");
                if(pt!=null)speaker.SelectVoice(pt.VoiceInfo.Name);speaker.SpeakAsync(answer);
            }
        } catch(OperationCanceledException){status.Text="Interrompido.";} catch(Exception ex){status.Text=ex.Message;}
        finally {active=null;turn.Dispose();}
    }
}

