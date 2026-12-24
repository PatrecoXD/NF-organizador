using NF.Core;

namespace NF.Infrastructure;

public sealed record RunReport(int Imported, int Linked, int Duplicates, int Pending, IReadOnlyList<string> Messages)
{
    public int XmlComplements { get; init; }
}
public sealed record WorkspaceSummary(int Notes, decimal Total, int Incoming, int Pending, int Duplicates);

public sealed class Workspace
{
    public string Root { get; }
    private static readonly string[] Folders=["BRUTO","NF","DUPLICADOS","PENDENCIAS","SISTEMA"];
    public Workspace(string root)
    {
        Root=Path.GetFullPath(root);
        Directory.CreateDirectory(Root); RejectLink(Root);
        foreach(var name in Folders) DirectorySafe(name);
        DirectorySafe("SISTEMA/confirmacao");
    }
    private string PathIn(string relative)
    {
        if(Path.IsPathRooted(relative)) throw new InvalidDataException("Caminho absoluto não permitido.");
        var full=Path.GetFullPath(Path.Combine(Root,relative));
        var prefix=Path.EndsInDirectorySeparator(Root)?Root:Root+Path.DirectorySeparatorChar;
        if(!full.StartsWith(prefix,OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal))
            throw new InvalidDataException("Caminho fora da pasta de trabalho.");
        return full;
    }
    private static void RejectLink(string path)
    {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Links simbólicos e pontos de junção não são permitidos.");
    }
    private string DirectorySafe(string relative)
    {
        var full=PathIn(relative);
        var current=Root;
        foreach(var segment in Path.GetRelativePath(Root,full).Split(Path.DirectorySeparatorChar))
        {
            current=Path.Combine(current,segment);
            Directory.CreateDirectory(current); RejectLink(current);
        }
        return full;
    }
    private static void RejectExistingLink(string path)
    {
        try { RejectLink(path); }
        catch(FileNotFoundException) { }
        catch(DirectoryNotFoundException) { }
    }
    private FileStream Lock()
    {
        var path=Path.Combine(DirectorySafe("SISTEMA"),"process.lock");
        RejectExistingLink(path);
        return new(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    }
    private Catalog OpenCatalog()
    {
        var path=Path.Combine(DirectorySafe("SISTEMA"),"catalog.db");
        RejectExistingLink(path); RejectExistingLink(path+"-wal"); RejectExistingLink(path+"-shm");
        if(!File.Exists(path)&&Directory.EnumerateFileSystemEntries(DirectorySafe("NF")).Any())
            throw new IOException("Catálogo ausente, mas NF já contém dados. Restaure o banco de um backup antes de processar.");
        return new(path);
    }
    private static bool Supported(string p)=>Path.GetExtension(p).ToLowerInvariant() is ".xml" or ".pdf";
    private IEnumerable<string> Inputs(string folder)=>Directory.EnumerateFiles(DirectorySafe(folder)).Where(Supported);
    public WorkspaceSummary Summary()
    {
        using var guard=Lock(); using var catalog=OpenCatalog();
        var notes=catalog.Entries();
        return new(notes.Count,notes.Sum(e=>e.Invoice.Total),Inputs("BRUTO").Count(),Inputs("PENDENCIAS").Count(),Inputs("DUPLICADOS").Count());
    }
    public IReadOnlyList<Entry> Documents()
    {
        using var guard=Lock(); using var catalog=OpenCatalog(); return catalog.Entries();
    }
    public RunReport Process()
    {
        using var guard=Lock(); using var catalog=OpenCatalog();
        var messages=new List<string>(); int imported=0,linked=0,duplicates=0,pending=0,xmlComplements=0;
        var inputs=Inputs("SISTEMA/confirmacao").Concat(Inputs("BRUTO")).Concat(Inputs("PENDENCIAS")).OrderBy(p=>Path.GetExtension(p).Equals(".xml",StringComparison.OrdinalIgnoreCase)?0:1).ToArray();
        foreach(var path in inputs)
        {
            var original=Path.GetFileName(path);
            try
            {
                RejectLink(path);
                string hash; FiscalInvoice? invoice=null;
                var ext=Path.GetExtension(path).ToLowerInvariant();
                using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                {
                    if(stream.Length>100L*1024*1024) throw new InvalidDataException("Arquivo acima de 100 MB.");
                    hash=DocumentFingerprint.Sha256(stream); stream.Position=0;
                    var known=catalog.FindHash(hash);
                    if(known is not null)
                    {
                        var stored=PathIn(known.Path);
                        if(!File.Exists(stored)||HashFile(stored)!=hash) throw new IOException("Arquivo catalogado ausente ou alterado; recuperação manual.");
                        stream.Dispose();
                        if(Path.GetDirectoryName(path)==PathIn("SISTEMA/confirmacao"))
                        {
                            FinishSource(path,stored,hash);
                            messages.Add("Confirmação recuperada: "+original);
                        }
                        else
                        {
                            var moved=MoveAside(path,"DUPLICADOS",hash);
                            if(HashFile(moved)!=hash)
                            { MoveAside(moved,"PENDENCIAS",HashFile(moved)); throw new IOException("Entrada alterada durante a separação."); }
                            duplicates++; messages.Add("Duplicado: "+original);
                        }
                        continue;
                    }
                    if(ext==".xml") invoice=NfeXmlReader.Read(stream);
                    else
                    {
                        var data=PdfKeyReader.ReadData(stream);
                        invoice=catalog.Find(data.AccessKey)?.Invoice ?? PdfKeyReader.TryCreateInvoice(data)
                            ?? throw new InvalidDataException("PDF sem campos inequívocos; aguarda XML correspondente.");
                    }
                    var current=catalog.Find(invoice.AccessKey);
                    if(ext==".xml" && current is not null && current.XmlPath.Length>0) throw new InvalidDataException("XML diferente para chave existente; conferir conflito.");
                    if(ext==".pdf" && current?.PdfPath is not null) throw new InvalidDataException("PDF diferente para chave existente; conferir conflito.");
                    var folder=DirectorySafe(invoice.Period.RelativeFolder);
                    var name=DocumentNaming.FileName(invoice,ext);
                    var target=Path.Combine(folder,name);
                    if(File.Exists(target)&&HashFile(target)!=hash)
                        target=Path.Combine(folder,DocumentNaming.BaseName(invoice)+"_"+invoice.AccessKey+ext);
                    if(File.Exists(target))
                    {
                        if(HashFile(target)!=hash) throw new IOException("Colisão de nome; arquivo original preservado.");
                    }
                    else
                    {
                        var temp=Path.Combine(folder,".import-"+Guid.NewGuid().ToString("N")+".tmp");
                        try
                        {
                            stream.Position=0;
                            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                            { stream.CopyTo(output); output.Flush(true); }
                            if(HashFile(temp)!=hash) throw new IOException("Falha de integridade da cópia.");
                            File.Move(temp,target);
                        }
                        finally { if(File.Exists(temp)) File.Delete(temp); }
                    }
                    catalog.Add(invoice,ext,Path.GetRelativePath(Root,target),hash,original);
                    stream.Dispose();
                    // Catálogo já gravado: uma interrupção deixa a confirmação recuperável.
                    if(current is null) imported++;
                    else if(ext==".xml") xmlComplements++;
                    else linked++;
                    FinishSource(path,target,hash);
                    messages.Add("Organizado: "+original+(ext==".pdf"&&current is null?" (PDF parcial; sem XML)":""));
                    if(ext==".xml"&&current is not null&&(current.Invoice.Total!=invoice.Total||current.Invoice.IssueDate!=invoice.IssueDate))
                        messages.Add("XML substituiu valores/data extraídos do PDF; confira o documento complementar.");
                }
            }
            catch(Exception ex) when(ex is not OutOfMemoryException && ex is not StackOverflowException)
            {
                pending++;
                messages.Add("Pendente: "+original+" — "+ex.Message);
                try
                {
                    if(File.Exists(path)&&Path.GetDirectoryName(path)!=PathIn("PENDENCIAS"))
                    { RejectLink(path); MoveAside(path,"PENDENCIAS",HashFile(path)); }
                }
                catch(Exception move) when(move is IOException or UnauthorizedAccessException)
                { messages.Add("Entrada mantida: "+move.Message); }
            }
        }
        foreach(var year in catalog.Entries().Select(e=>e.Invoice.IssueDate.Year).Distinct())
        {
            var target=PathIn(Path.Combine("NF",year.ToString("D4",System.Globalization.CultureInfo.InvariantCulture),$"Notas_Fiscais_{year}.xlsx"));
            if(!File.Exists(target))catalog.MarkDirty(year);
        }
        foreach(var year in catalog.DirtyYears())
        {
            try
            {
                DirectorySafe(Path.Combine("NF",year.ToString("D4",System.Globalization.CultureInfo.InvariantCulture)));
                DirectorySafe("SISTEMA/backups");
                RejectExistingLink(PathIn(Path.Combine("NF",year.ToString("D4",System.Globalization.CultureInfo.InvariantCulture),$"Notas_Fiscais_{year}.xlsx")));
                WorkbookExporter.Export(Root,year,catalog.Entries(year)); catalog.Clean(year);
                messages.Add("Excel atualizado: "+year);
            }
            catch(Exception ex) when(ex is not OutOfMemoryException && ex is not StackOverflowException)
            { pending++; messages.Add("Excel pendente "+year+": "+ex.Message); }
        }
        try
        {
            File.AppendAllLines(PathIn("SISTEMA/historico.log"),new[]{DateTimeOffset.Now.ToString("O")}.Concat(messages));
        }
        catch(IOException ex){messages.Add("Histórico não gravado: "+ex.Message);}
        return new(imported,linked,duplicates,pending,messages){XmlComplements=xmlComplements};
    }
    private static string HashFile(string path)
    { RejectLink(path); using var stream=File.OpenRead(path); return DocumentFingerprint.Sha256(stream); }
    private void FinishSource(string source,string stored,string hash)
    {
        var folder=DirectorySafe("SISTEMA/confirmacao");
        var staged=source;
        if(Path.GetDirectoryName(source)!=folder)
        {
            staged=Path.Combine(folder,Guid.NewGuid().ToString("N")+Path.GetExtension(source).ToLowerInvariant());
            File.Move(source,staged);
        }
        // A cópia deslocada só pode ser removida se seus bytes e o arquivo organizado coincidirem.
        if(HashFile(staged)!=hash||HashFile(stored)!=hash)
            throw new IOException("Confirmação divergiu; documento preservado em SISTEMA/confirmacao.");
        File.Delete(staged);
    }
    private string MoveAside(string source,string directory,string hash)
    {
        var folder=DirectorySafe(directory);
        var name=Path.GetFileNameWithoutExtension(source);
        if(name.Length>70) name=name[..70];
        var ext=Path.GetExtension(source);
        for(var i=0;i<10000;i++)
        {
            var target=Path.Combine(folder,$"{name}_{hash[..12]}_{i:D4}{ext}");
            if(File.Exists(target)) continue;
            File.Move(source,target); return target;
        }
        throw new IOException("Limite de colisões atingido.");
    }
}
