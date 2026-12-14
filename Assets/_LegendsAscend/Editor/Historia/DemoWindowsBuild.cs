using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LegendsAscend.EditorTools
{
    public static class DemoWindowsBuild
    {
        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Solo en lote");
            const string qa="Builds/Informes/Legends Acends v1/";
            var output=Environment.GetEnvironmentVariable("LEGENDS_BUILD_DIR");
            if(string.IsNullOrEmpty(output))output="Builds";
            var path=Path.GetFullPath(Path.Combine(output,"Legends Acends v1","Legends Acends v1.exe"));
            if(File.Exists(path))throw new IOException("La demo ya existe. No se sobrescribe.");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Directory.CreateDirectory(qa);
            var build=new BuildPlayerOptions
            {
                scenes=new[]{"Assets/_LegendsAscend/Scenes/Menu_Inicio.unity","Assets/_LegendsAscend/Scenes/Asteria_Mundo.unity"},
                target=BuildTarget.StandaloneWindows64,
                locationPathName=path,
                options=BuildOptions.CompressWithLz4
            };
            var report=BuildPipeline.BuildPlayer(build);
            var r=report.summary;
            File.WriteAllText(qa+"Build.txt",$"{r.result} Windows x64 {r.outputPath} bytes={r.totalSize} time={r.totalTime} errors={r.totalErrors} warnings={r.totalWarnings}");
            using(var file=new StreamWriter(qa+"BuildMessages.txt"))
                foreach(var step in report.steps)
                foreach(var message in step.messages)
                    if(message.type!=LogType.Log)file.WriteLine(message.type+" "+message.content);
            if(r.result!=BuildResult.Succeeded || r.totalErrors!=0)throw new Exception("Falló la compilación de Windows");
        }
    }
}
