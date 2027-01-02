using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace InfinityToolkit
{
    public static partial class Hub
    {
        // Keep reports out of saves, platform folders and automatic preference writes.
        static bool confirmHistory;
        static string historyNotice="";
        static readonly UTF8Encoding strictUtf8=new UTF8Encoding(false,true);
        static string HistoryPath()
        {
            string dir=Path.Combine(Root,"InfinityToolkit");
            if (!Directory.Exists(dir) || (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)
                throw new IOException();
            string path=Path.Combine(dir,SnapshotName);
            if (File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException();
            return path;
        }
        static string EncodeField(string value,int max)
        {
            if (value==null || value.Length>max) throw new InvalidDataException();
            return Convert.ToBase64String(strictUtf8.GetBytes(value));
        }
        static string DecodeField(string field,int max)
        {
            string value=strictUtf8.GetString(Convert.FromBase64String(field));
            if (value.Length>max || value.IndexOf('\0')>=0) throw new InvalidDataException();
            return value;
        }
        static List<Entry> ReadEntries(string path)
        {
            if (new FileInfo(path).Length>3*1024*1024) throw new InvalidDataException();
            var result=new List<Entry>();
            using (var f=new StreamReader(path,strictUtf8,false))
            {
                if (f.ReadLine()!="InfinityHistory1\t"+Project) throw new InvalidDataException();
                string line;
                while ((line=f.ReadLine())!=null)
                {
                    string[] parts=line.Split('\t');
                    if (result.Count>=128 || parts.Length!=4 || (parts[0]!="0" && parts[0]!="1")) throw new InvalidDataException();
                    result.Add(new Entry { Native=parts[0]=="1",Id=DecodeField(parts[1],256),
                        Name=DecodeField(parts[2],512), Text=DecodeField(parts[3],4096) });
                }
            }
            return result;
        }
        static void SaveEntries()
        {
            string file=HistoryPath();
            bool exists=File.Exists(file);
            if (exists) ReadEntries(file);
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using (var output=new StreamWriter(new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None),strictUtf8))
                {
                    output.WriteLine("InfinityHistory1\t"+Project);
                    foreach (Entry line in lines)
                        output.WriteLine((line.Native?"1":"0")+"\t"+EncodeField(line.Id,256)+"\t"+
                            EncodeField(line.Name,512)+"\t"+EncodeField(line.Text,4096));
                }
                if (ReadEntries(temp).Count!=lines.Count) throw new InvalidDataException();
                if (exists) File.Replace(temp,file,null);
                else File.Move(temp,file);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        static void LoadEntries()
        {
            List<Entry> snapshot=ReadEntries(HistoryPath());
            Interrupt();
            lines.Clear(); lines.AddRange(snapshot);
            remember=true;
        }
        static void HistoryControls()
        {
            if (branch.Length==0) { Info("Enter a campaign for snapshot controls."); return; }
            Info("Optional local snapshot. Dialogue may contain spoilers or names. It is readable by anyone with access to this installation.");
            Info("InfinityToolkit/"+SnapshotName+"   /   "+lines.Count+" lines in memory. No automatic writes.");
            try
            {
                if (Click("Load saved history and replace session history"))
                {
                    LoadEntries(); confirmHistory=false; historyNotice="Loaded "+lines.Count+" reported lines.";
                }
                if (remember && lines.Count>0 && Click("Save session history and replace prior snapshot"))
                {
                    SaveEntries(); confirmHistory=false; historyNotice="Saved "+lines.Count+" reported lines.";
                }
                if (!confirmHistory)
                {
                    if (Click("Remove local snapshot…")) confirmHistory=true;
                }
                else if (Click("Confirm removal of this branch’s dialogue snapshot"))
                {
                    confirmHistory=false;
                    string file=HistoryPath();
                    ReadEntries(file);
                    File.Delete(file);
                    historyNotice="Saved dialogue removed. Session history is unchanged.";
                }
                else if (Click("Keep saved history")) confirmHistory=false;
            }
            catch (Exception) { confirmHistory=false; historyNotice="History unavailable. Check the file, format and folder permissions."; }
            if (historyNotice.Length>0) Info(historyNotice);
        }
    }
}
