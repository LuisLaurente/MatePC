using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.ComponentModel;

// Build-time utility only. Creates an MSI database and embeds the CAB, without installing it.
static class Package {
    const string Dll="msi.dll";
    [DllImport(Dll,CharSet=CharSet.Unicode)] static extern int MsiOpenDatabase(string file,IntPtr mode,out int db);
    [DllImport(Dll,CharSet=CharSet.Unicode)] static extern int MsiDatabaseImport(int db,string folder,string file);
    [DllImport(Dll,CharSet=CharSet.Unicode)] static extern int MsiGetSummaryInformation(int db,string path,int count,out int summary);
    [DllImport(Dll,CharSet=CharSet.Unicode)] static extern int MsiSummaryInfoSetProperty(int summary,int property,int type,int value,IntPtr time,string text);
    [DllImport(Dll)] static extern int MsiSummaryInfoPersist(int summary);
    [DllImport(Dll)] static extern int MsiDatabaseCommit(int db);
    [DllImport(Dll)] static extern int MsiCloseHandle(int handle);
    [DllImport(Dll)] static extern int MsiCreateRecord(int fields);
    [DllImport(Dll,CharSet=CharSet.Unicode)] static extern int MsiRecordSetStream(int record,int field,string path);
    [DllImport(Dll,CharSet=CharSet.Unicode)] static extern int MsiDatabaseOpenView(int db,string sql,out int view);
    [DllImport(Dll)] static extern int MsiViewExecute(int view,int record);
    static int db;
    static void Check(int result) { if(result!=0) throw new Win32Exception(result); }

    static void Table(string name,string columns,string types,string keys,params string[] rows) {
        var content=new StringBuilder();
        content.AppendLine(columns.Replace(' ','\t'));
        content.AppendLine(types.Replace(' ','\t'));
        content.AppendLine(name+"\t"+keys.Replace(' ','\t'));
        int width=columns.Split(' ').Length;
        foreach (string row in rows) {
            if (row.Split(';').Length!=width) throw new Exception(name+" incorrect columns: "+row);
            content.AppendLine(row.Replace(';','\t').Replace('^',';'));
        }
        string file=name+".idt";
        File.WriteAllText(file,content.ToString(),Encoding.GetEncoding(1252));
        try { Check(MsiDatabaseImport(db,Environment.CurrentDirectory,file)); }
        catch(Exception e) { throw new Exception(name+": "+e.Message); }
    }
    static void Tables() {
        Table("Property","Property Value","s72 l0","Property",
            "ProductName;MatePC","Manufacturer;MatePC","ProductVersion;"+Release.Version,
            "ProductCode;"+Release.Product,"UpgradeCode;"+Release.Family,"ProductLanguage;3082",
            "ARPNOMODIFY;1","INSTALLLEVEL;1","SecureCustomProperties;OLDERPRODUCTS^NEWERPRODUCTS");
        Table("Directory","Directory Directory_Parent DefaultDir","s72 S72 l255","Directory",
            "TARGETDIR;;SourceDir","LocalAppDataFolder;TARGETDIR;.","ProgramsDir;LocalAppDataFolder;Programs",
            "INSTALLDIR;ProgramsDir;MatePC","ProgramMenuFolder;TARGETDIR;.",
            "StartupFolder;TARGETDIR;.");
        Table("Component","Component ComponentId Directory_ Attributes Condition KeyPath","s72 S38 s72 i2 S255 S72","Component",
            "App;{5AB177E0-AE75-4791-8DEA-88BDC3F7A8CF};INSTALLDIR;4;;InstallPath");
        Table("Registry","Registry Root Key Name Value Component_","s72 i2 l255 L255 L0 s72","Registry",
            @"InstallPath;1;Software\MatePC;InstallPath;[INSTALLDIR];App");
        Table("Feature","Feature Feature_Parent Title Description Display Level Directory_ Attributes",
            "s38 S38 L64 L255 I2 i2 S72 i2","Feature","Main;;MatePC;;1;1;INSTALLDIR;0");
        Table("FeatureComponents","Feature_ Component_","s38 s72","Feature_ Component_","Main;App");
        Table("File","File Component_ FileName FileSize Version Language Attributes Sequence",
            "s72 s72 l255 i4 S72 S20 I2 i2","File",
            "Program;App;MatePC.exe;"+new FileInfo("MatePC.exe").Length+";"+Release.Version+".0;;512;1",
            "Guide;App;README.md;"+new FileInfo("README.md").Length+";;;512;2");
        Table("Media","DiskId LastSequence DiskPrompt Cabinet VolumeLabel Source","i2 i4 L64 S255 S32 S72","DiskId",
            "1;2;;#payload.cab;;");
        Table("Shortcut","Shortcut Directory_ Name Component_ Target Arguments Description Hotkey Icon_ IconIndex ShowCmd WkDir",
            "s72 s72 l128 s72 s72 S255 L255 I2 S72 I2 I2 S72","Shortcut",
            "StartMenu;ProgramMenuFolder;MatePC;App;[#Program];;MatePC;;;;1;INSTALLDIR");
        Table("Upgrade","UpgradeCode VersionMin VersionMax Language Attributes Remove ActionProperty",
            "s38 S20 S20 S255 i4 S255 s72","UpgradeCode VersionMin VersionMax Language Attributes",
            Release.Family+";0.0.0;"+Release.Version+";;256;;OLDERPRODUCTS",
            Release.Family+";"+Release.Version+";;;2;;NEWERPRODUCTS");
        Table("LaunchCondition","Condition Description","s255 l255","Condition",
            "Installed OR NOT NEWERPRODUCTS;Ya hay una versión más reciente de MatePC.");
        Table("CustomAction","Action Type Source Target","s72 i2 S72 S255","Action",
            "CleanupLogin;51;LoginDirectory;[StartupFolder]");
        Table("RemoveFile","FileKey Component_ FileName DirProperty InstallMode","s72 s72 L255 s72 i2","FileKey",
            "StartupLink;App;MPLOGIN.LNK|MatePC - Inicio.lnk;LoginDirectory;2");
        Table("InstallExecuteSequence","Action Condition Sequence","s72 S255 I2","Action",
            "FindRelatedProducts;;25","LaunchConditions;;100","CostInitialize;;800","FileCost;;900","CostFinalize;;1000",
            "InstallValidate;;1400","InstallInitialize;;1500","RemoveExistingProducts;OLDERPRODUCTS;1510",
            "CleanupLogin;REMOVE=\"ALL\" AND NOT UPGRADINGPRODUCTCODE;1520",
            "ProcessComponents;;1600","UnpublishFeatures;;1800","RemoveRegistryValues;;2600",
            "RemoveShortcuts;;3200","RemoveFiles;;3500","RemoveFolders;;3600","CreateFolders;;3700",
            "InstallFiles;;4000","CreateShortcuts;;4500","WriteRegistryValues;;5000","RegisterUser;;6000",
            "RegisterProduct;;6100","PublishFeatures;;6300","PublishProduct;;6400","InstallFinalize;;6600");
    }
    static void Generate() {
        File.WriteAllText("payload.ddf",@".OPTION EXPLICIT
.Set CabinetNameTemplate=payload.cab
.Set DiskDirectoryTemplate=.
.Set MaxDiskSize=0
.Set Cabinet=on
.Set Compress=on
.Set CompressionType=MSZIP
MatePC.exe Program
README.md Guide
",Encoding.ASCII);
        using (var tool=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"makecab.exe"),"/F payload.ddf") {
            UseShellExecute=false,CreateNoWindow=true
        })) {
            tool.WaitForExit();
            if (tool.ExitCode!=0) throw new Exception("makecab failed");
        }
        Check(MsiOpenDatabase("MatePC.msi",new IntPtr(3),out db));
        int summary=0,view=0,record=0;
        try {
            File.WriteAllText("Code.idt","\r\n\r\n1252\t_ForceCodepage\r\n",Encoding.ASCII);
            Check(MsiDatabaseImport(db,Environment.CurrentDirectory,"Code.idt"));
            Tables();
            Check(MsiDatabaseOpenView(db,"INSERT INTO `_Streams` (`Name`,`Data`) VALUES ('payload.cab', ?)",out view));
            record=MsiCreateRecord(1);
            Check(MsiRecordSetStream(record,1,Path.GetFullPath("payload.cab")));
            Check(MsiViewExecute(view,record));
            Check(MsiGetSummaryInformation(db,null,16,out summary));
            Check(MsiSummaryInfoSetProperty(summary,1,2,1252,IntPtr.Zero,null));
            foreach (var p in new[]{2,3,4,7,9,18}) {
                string value=p==2 ? "Installation Database" : p==7 ? "Intel;3082" : p==9 ?
                    Guid.NewGuid().ToString("B").ToUpperInvariant() : "MatePC";
                Check(MsiSummaryInfoSetProperty(summary,p,30,0,IntPtr.Zero,value));
            }
            Check(MsiSummaryInfoSetProperty(summary,14,3,500,IntPtr.Zero,null));
            Check(MsiSummaryInfoSetProperty(summary,15,3,10,IntPtr.Zero,null));
            Check(MsiSummaryInfoPersist(summary));
            Check(MsiDatabaseCommit(db));
        } finally {
            foreach(var handle in new[]{summary,record,view,db}) if(handle!=0) MsiCloseHandle(handle);
        }
    }
    static int Main() {
        try { Generate(); return 0; } catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}

