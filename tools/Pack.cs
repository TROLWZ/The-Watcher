using System;
using System.IO;
using System.IO.Compression;

static class Pack {
    static void Main() {
        const string archive="TheWatcher-Portable-x64.zip";
        string pending=archive+".new";
        string[] names={"TheWatcher.exe","Watcher.Graphics.dll","README.md","portable.flag","Watcher.ico"};
        using(var file=new FileStream(pending,FileMode.Create))
        using(var zip=new ZipArchive(file,ZipArchiveMode.Create)) {
            foreach(var name in names) {
                var item=zip.CreateEntry(name,CompressionLevel.Optimal);
                using(var source=File.OpenRead(Path.Combine("release",name)))
                using(var dest=item.Open())source.CopyTo(dest);
            }
        }
        if(File.Exists(archive))File.Replace(pending,archive,null);
        else File.Move(pending,archive);
    }
}
