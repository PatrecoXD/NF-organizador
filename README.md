# NF-organizador

Organizador local de notas fiscais para Windows, com catálogo SQLite, organização por ano e mês, Excel anual e interface Corporate Dark. Sem conta, API ou internet para processamento. Não exige Microsoft Excel instalado para gerar XLSX.

> **Versão 1.0.0 — lançamento inicial.** A distribuição depende da aprovação dos testes automatizados. A homologação manual em Windows limpo e com documentos representativos ainda está pendente; comece com cópias e mantenha backups.

## Começar

1. Acesse [Releases](https://github.com/PatrecoXD/NF-organizador/releases) e baixe o ZIP Windows x64 da versão publicada.
2. Extraia todo o ZIP para uma pasta local gravável. Não execute de dentro do ZIP nem de Program Files.
3. Abra `Organizador.exe`. As pastas de trabalho são criadas junto ao executável. Em Configurações, é possível escolher outra pasta para a sessão atual.
4. Coloque XML e PDF diretamente na pasta BRUTO, mesmo que sejam de meses e anos diferentes.
5. Clique em **Processar novos documentos**. Consulte o resultado, as planilhas e as pendências. Feche o Excel antes de processar.
6. Nas próximas execuções, novas notas e complementos atualizam o catálogo sem dupla contabilização. Faça backups da pasta de trabalho inteira.

## Organização

```text
Organizador NF/
  Organizador.exe
  NF-CLI.exe
  BRUTO/
  NF/
    2026/
      Notas_Fiscais_2026.xlsx
      01 - Janeiro/
      12 - Dezembro/
  DUPLICADOS/
  PENDENCIAS/
  SISTEMA/
    catalog.db
    historico.log
    backups/
    confirmacao/
```

Exemplo: `2026-12-05_EMPRESA_NF-1234_150,00.xml`. A chave de acesso desambigua nomes conflitantes. O conteúdo arquivado é preservado; cópias repetidas são separadas sem dupla contabilização.

## Documentos suportados

- XML de NF-e e NFC-e versão 4.00, com validação estrutural da chave, data, número, série e identificação do emitente; protocolo, quando presente, deve corresponder à chave. CNPJ e chave alfanuméricos são aceitos conforme o formato das notas técnicas 2025.001 e 2026.004.
- DANFE PDF textual, com identificação do tipo e chave única válida: pode complementar uma nota catalogada. Na ausência do XML, a extração parcial só é aceita para layouts com campos explicitamente rotulados e coerentes (emitente, CPF/CNPJ do emitente, data de emissão e valor total da nota). O restante fica em branco; o XML posterior tem prioridade.
- PDF digitalizado, criptografado, layout ambíguo, XML desconhecido, NFS-e, CT-e e demais modelos não validados ficam em pendências. Não há OCR. Arquivos de outras extensões não são processados.
- Não há validação completa de XSD, assinatura digital, cancelamentos posteriores ou situação fiscal atual perante a SEFAZ. O catálogo não substitui escrituração fiscal.

## Planilhas

Um XLSX por ano, com 12 abas mensais, filtros, valores numéricos, total visível e links relativos. Campos: data de emissão, número, série, modelo, emitente e destinatário, CPF/CNPJ, descrição, categoria, valores, tributos, chave de acesso, XML/PDF, data de processamento, status e observações.

Edite apenas **Categoria** e **Observações**: esses dados são preservados por chave ao atualizar. Os demais campos são reconstruídos a partir do catálogo. Planilhas anteriores são copiadas para SISTEMA/backups. Planilha ausente é regenerada; planilha desconhecida, corrompida ou bloqueada não é substituída silenciosamente.

## Modo headless

```powershell
.\NF-CLI.exe status
.\NF-CLI.exe processar
.\NF-CLI.exe processar "D:\Documentos\NF"
.\NF-CLI.exe ajuda
```

Códigos de saída: 0 = sucesso; 1 = pendências de processamento; 2 = erro de execução ou argumentos.

## Segurança e recuperação

- SHA-256 identifica arquivos idênticos; chave identifica a nota. XMLs ou PDFs diferentes para a mesma chave são tratados como conflitos, não sobrescritos.
- A cópia é verificada antes da gravação do catálogo. A confirmação intermediária é recuperável; a entrada só é removida quando existe cópia íntegra catalogada.
- O SQLite marca anos que precisam de exportação, permitindo recuperar Excel bloqueado em execução posterior. O lock impede processos concorrentes cooperativos.
- Não altere os arquivos de SISTEMA manualmente. Se o catálogo desaparecer e NF contiver arquivos, o sistema bloqueia o processamento para evitar perda de histórico. Restaure o banco a partir de backup da pasta inteira.
- Os documentos e logs são locais. Nunca versione dados fiscais reais no GitHub público.

## Interface e arquitetura

Corporate Dark: preto azulado #10141C, azul grafite #1B2431, azul acinzentado #26354A, azul corporativo #315E91 e cinza claro #D1D5DB. Menu lateral, ajuda contextual e manual Como funciona. Alterações na direção artística exigem aprovação.

.NET 10 LTS / C#, WPF, SQLite, ClosedXML e PdfPig. O núcleo é independente da interface. Os projetos Desktop e CLI reutilizam o mesmo motor de processamento. APIs e SaaS são possibilidades futuras e não dependências da versão atual.

## Desenvolvimento e validação

Com o SDK .NET 10 instalado:

```powershell
dotnet run --project tests/NF.Core.Tests -c Release
dotnet run --project tests/NF.Integration.Tests -c Release
dotnet build src/NF.Desktop -c Release
```

Consulte [protocolo de validação](docs/VALIDACAO.md) e [GitHub Actions](https://github.com/PatrecoXD/NF-organizador/actions). A CI compila e executa testes de domínio e integração em Windows e Linux, compila WPF no Windows e gera pacote autocontido após aprovação.

## Roadmap

- [x] Fundação técnica e motor XML.
- [x] Catálogo SQLite, SHA-256, nomenclatura, processamento incremental.
- [x] PDF complementar e extração parcial de layouts explícitos.
- [x] Excel anual com abas mensais, links e backups.
- [x] Interface Windows, modo headless, manual integrado.
- [ ] Ampliar cobertura com amostras anonimizadas de layouts reais.
- [ ] Homologação em Windows limpo, testes operacionais e de carga.
- [ ] Homologação operacional ampliada após o lançamento inicial.

## Atualizações

Consulte o [histórico de versões](CHANGELOG.md). Não há atualização automática. Feche o aplicativo e o Excel, faça backup da pasta inteira e substitua apenas os arquivos de distribuição, preservando BRUTO, NF, DUPLICADOS, PENDENCIAS e SISTEMA. Leia as notas de cada versão antes de atualizar.

Não há garantia absoluta de ausência de bugs. O lançamento inicial não equivale a homologação fiscal ou operacional completa.
