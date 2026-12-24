using NF.Infrastructure;

if(args.Length>2 || args.Length==0 || args[0] is not ("processar" or "status" or "ajuda"))
{
    Console.Error.WriteLine("Uso: NF-CLI processar|status|ajuda [pasta de trabalho]");
    return 2;
}
if(args[0]=="ajuda")
{
    Console.WriteLine("Coloque XML/PDF em BRUTO. Execute processar. Consulte NF, DUPLICADOS e PENDENCIAS. O sistema não consulta a SEFAZ.");
    return 0;
}
try
{
    var workspace=new Workspace(args.Length==2?args[1]:AppContext.BaseDirectory);
    if(args[0]=="status")
    {
        var s=workspace.Summary();
        Console.WriteLine($"Notas: {s.Notes} | Valor: {s.Total:C2} | Entrada: {s.Incoming} | Pendências: {s.Pending} | Duplicados: {s.Duplicates}");
        return 0;
    }
    var result=workspace.Process();
    foreach(var message in result.Messages) Console.WriteLine(message);
    Console.WriteLine($"Novas notas: {result.Imported} | PDFs vinculados: {result.Linked} | XMLs complementares: {result.XmlComplements} | Duplicadas: {result.Duplicates} | Pendências: {result.Pending}");
    return result.Pending==0?0:1;
}
catch(Exception ex) { Console.Error.WriteLine(ex.Message); return 2; }
