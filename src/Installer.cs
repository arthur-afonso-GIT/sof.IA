using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal class Installer {
    [STAThread] static void Main(){
        try {
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","sof.IA");
            Directory.CreateDirectory(dir);
            string exe=Path.Combine(dir,"sof.IA.exe");
            using(var resource=Assembly.GetExecutingAssembly().GetManifestResourceStream("app"))
            using(var file=File.Create(exe+".new"))resource.CopyTo(file);
            if(File.Exists(exe))File.Replace(exe+".new",exe,null);else File.Move(exe+".new",exe);
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic shortcut=shell.CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"sof.IA.lnk"));
            shortcut.TargetPath=exe;shortcut.WorkingDirectory=dir;shortcut.Save();
            MessageBox.Show("Instalado. Abra sof.IA pelo menu Iniciar.","sof.IA");
        } catch(Exception ex){MessageBox.Show(ex.Message,"Falha ao instalar");Environment.ExitCode=1;}
    }
}
