using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using NF.Infrastructure;

namespace NF.Desktop;

public partial class MainWindow : Window
{
    private Workspace? workspace;
    private bool busy;
    private string lastReport="Nenhum processamento nesta sessão.";
    private static readonly CultureInfo Br=CultureInfo.GetCultureInfo("pt-BR");
    private sealed record FileItem(string Label,string Path) { public override string ToString()=>Label; }

    public MainWindow()
    {
        InitializeComponent();
        Closing += (_, e) => { if(busy){e.Cancel=true;Status.Text="Aguarde a conclusão da operação antes de fechar.";} };
        try { workspace=new Workspace(AppContext.BaseDirectory); }
        catch(Exception ex) { Status.Text="Escolha uma pasta gravável em Configurações: "+ex.Message; }
        Nav.SelectedIndex=workspace is null?7:0;
    }
    private void Navigate(object sender,SelectionChangedEventArgs e) { if(IsLoaded || Nav.SelectedIndex>=0) ShowPage(); }
    private void Refresh(object sender,RoutedEventArgs e)=>ShowPage();
    private void ShowPage()
    {
        if(busy || Nav.SelectedIndex<0) return;
        var index=Nav.SelectedIndex;
        PageTitle.Text=((ListBoxItem)Nav.SelectedItem).Content.ToString();
        Overview.Visibility=Visibility.Collapsed; FileList.Visibility=Visibility.Collapsed; Details.Visibility=Visibility.Collapsed;
        ChooseButton.Visibility=index==7?Visibility.Visible:Visibility.Collapsed;
        RunButton.IsEnabled=workspace is not null; FolderButton.IsEnabled=workspace is not null;
        PageDescription.Text=index switch
        {
            0=>"Acompanhe o catálogo e as novas entradas.",
            1=>"O processamento é incremental e acontece inteiramente neste computador.",
            2=>"Notas catalogadas. Clique duas vezes para abrir o documento disponível.",
            3=>"Uma planilha por ano. Clique duas vezes para abrir.",
            4=>"Cópias idênticas preservadas, sem contabilização adicional.",
            5=>"Documentos que precisam de conferência. Serão tentados novamente ao processar.",
            6=>"Registro local de operações e erros.",
            7=>"Defina onde seus documentos e planilhas serão armazenados.",
            _=>"Manual de uso e explicações das regras de processamento."
        };
        try
        {
            if(index==8){ ShowText(Help); return; }
            if(index==7){ShowText("Pasta atual: "+(workspace?.Root??"não definida")+"\n\nA pasta padrão é a do executável. A alteração vale para esta sessão. Mova a pasta inteira para preservar os vínculos relativos; não mova apenas o Excel. Faça backups regulares.");return;}
            if(workspace is null){ShowText("Escolha a pasta de trabalho em Configurações.");return;}
            switch(index)
            {
                case 0:
                    var s=workspace.Summary(); Notes.Text=s.Notes.ToString(Br); Total.Text=s.Total.ToString("C2",Br);
                    Incoming.Text=s.Incoming.ToString(Br); Pending.Text=s.Pending.ToString(Br); Overview.Visibility=Visibility.Visible; break;
                case 1: ShowText(lastReport);break;
                case 2: ShowFiles(workspace.Documents().OrderByDescending(x=>x.Invoice.IssueDate).Select(x=>new FileItem(
                    $"{x.Invoice.IssueDate:dd/MM/yyyy}  |  NF {x.Invoice.Number}  |  {x.Invoice.IssuerName}  |  {x.Invoice.Total.ToString("C2",Br)}",Path.Combine(workspace.Root,x.XmlPath.Length>0?x.XmlPath:x.PdfPath??throw new InvalidDataException("Documento ausente."))))); break;
                case 3: ShowFiles(Directory.EnumerateFiles(Path.Combine(workspace.Root,"NF"),"Notas_Fiscais_*.xlsx",SearchOption.AllDirectories).Select(p=>new FileItem(Path.GetFileName(p),p))); break;
                case 4: ShowFolder("DUPLICADOS");break;
                case 5: ShowFolder("PENDENCIAS");break;
                case 6:
                    var log=Path.Combine(workspace.Root,"SISTEMA","historico.log");
                    ShowText(File.Exists(log)?string.Join(Environment.NewLine,File.ReadLines(log).TakeLast(500)):"Nenhum histórico."); break;
            }
            Status.Text="Pasta de trabalho: "+workspace.Root;
        }
        catch(Exception ex){ShowText("Não foi possível consultar os dados.\n"+ex.Message); Status.Text="Consulta pendente.";}
    }
    private void ShowText(string text){Details.Text=text;Details.Visibility=Visibility.Visible;}
    private void ShowFiles(IEnumerable<FileItem> files)
    {
        var items=files.ToArray();
        if(items.Length==0){ShowText("Nenhum arquivo nesta área.");return;}
        FileList.ItemsSource=items;FileList.Visibility=Visibility.Visible;
    }
    private void ShowFolder(string name)=>ShowFiles(Directory.EnumerateFiles(Path.Combine(workspace!.Root,name)).Select(p=>new FileItem(Path.GetFileName(p),p)));
    private void OpenSelected(object sender,MouseButtonEventArgs e){if(FileList.SelectedItem is FileItem item) Open(item.Path);}
    private void OpenIncoming(object sender,RoutedEventArgs e){if(workspace is not null) Open(Path.Combine(workspace.Root,"BRUTO"));}
    private void Open(string path)
    {
        try { if(!File.Exists(path)&&!Directory.Exists(path))throw new IOException("Arquivo não localizado."); Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
        catch(Exception ex){Status.Text="Não foi possível abrir: "+ex.Message;}
    }
    private void ChooseRoot(object sender,RoutedEventArgs e)
    {
        var dialog=new OpenFolderDialog{Title="Escolha a pasta de trabalho"};
        if(dialog.ShowDialog(this)!=true)return;
        try {workspace=new Workspace(dialog.FolderName);lastReport="Pasta de trabalho alterada.";ShowPage();}
        catch(Exception ex){Status.Text=ex.Message;}
    }
    private async void Run(object sender,RoutedEventArgs e)
    {
        if(workspace is null||busy)return;
        var current=workspace;busy=true;RunButton.IsEnabled=FolderButton.IsEnabled=RefreshButton.IsEnabled=ChooseButton.IsEnabled=Nav.IsEnabled=false;
        Status.Text="Processando documentos. Não feche a aplicação durante a operação.";
        try
        {
            var report=await Task.Run(current.Process);
            lastReport=$"Novas notas: {report.Imported} | PDFs vinculados: {report.Linked} | XMLs complementares: {report.XmlComplements} | Duplicadas: {report.Duplicates} | Pendências: {report.Pending}\n\n"+string.Join(Environment.NewLine,report.Messages);
        }
        catch(Exception ex){lastReport="Processamento interrompido. Os arquivos devem ser conferidos antes de tentar novamente.\n"+ex.Message;}
        finally
        {
            busy=false; RunButton.IsEnabled=FolderButton.IsEnabled=RefreshButton.IsEnabled=ChooseButton.IsEnabled=Nav.IsEnabled=true;
            Nav.SelectedIndex=1;ShowPage();
        }
    }

    internal void SmokeTest()
    {
        if(workspace is null)throw new InvalidOperationException("Pasta de teste indisponível.");
        for(var i=0;i<Nav.Items.Count;i++)
        {
            Nav.SelectedIndex=i; ShowPage();
            if(string.IsNullOrWhiteSpace(PageTitle.Text)||Status.Text=="Consulta pendente.")
                throw new InvalidOperationException("Falha ao abrir uma tela: "+i);
        }
        if(!Details.Text.Contains("COMO FUNCIONA"))throw new InvalidOperationException("Manual indisponível.");
    }

    private const string Help="""
    COMO FUNCIONA

    1. Coloque os arquivos XML e PDF diretamente na pasta BRUTO.
    2. Clique em Processar novos documentos. O sistema analisa a chave, a data de emissão e os valores.
    3. As notas são organizadas em NF / Ano / Mês. Um Excel por ano contém 12 abas.
    4. Arquivos com bytes iguais são separados em DUPLICADOS, sem contar a nota novamente.
    5. Arquivos incompletos ou conflitantes ficam em PENDENCIAS. O sistema tenta novamente nas próximas execuções.
    
    XML E PDF
    XML de NF-e/NFC-e 4.00 é a fonte prioritária. PDF legível com chave única pode complementar o XML. Sem XML, somente DANFE textual com campos explicitamente rotulados e coerentes é catalogado como parcial; os campos ausentes ficam vazios. O XML posterior substitui os dados parciais sem duplicar a nota. Outros layouts, digitalizações e ambiguidades ficam em pendências. Não há OCR nesta versão.

    PLANILHAS
    Abra a área Planilhas para consultar os arquivos. Feche o Excel antes de processar. O sistema preserva Categoria e Observações por chave; outros campos são reconstruídos a partir do catálogo. Backups das versões anteriores ficam em SISTEMA/backups. Se um Excel estiver ausente, será recriado ao processar. Não edite outras colunas.

    SEGURANÇA
    A validação é local e não confirma autorização atual na SEFAZ. Não exclua o banco SISTEMA/catalog.db. Faça backups da pasta inteira, não apenas do Excel. Nenhum documento é enviado à internet.

    LANÇAMENTO INICIAL
    Comece com cópias dos documentos e mantenha backups completos. A homologação manual em Windows limpo e com layouts fiscais representativos ainda está pendente. Consulte as notas de versão antes de atualizar.
    """;
}
