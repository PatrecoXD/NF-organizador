# NF-organizador

Organizador de notas fiscais para Windows, projetado para funcionar localmente, sem internet, sem conta e sem depender do Microsoft Excel para gerar planilhas.

> Estado: em desenvolvimento. Ainda não existe versão estável ou executável validado. Não utilize documentos reais em versões experimentais.

## Como a aplicação deverá funcionar

1. Coloque os XML e PDF na pasta BRUTO, mesmo que sejam de meses e anos diferentes.
2. Abra o Organizador.exe e escolha Processar novos documentos.
3. O motor identifica o documento, extrai os campos, verifica duplicidades e organiza por data de emissão.
4. Cada nota é renomeada e vinculada à planilha anual, na aba do mês correspondente.
5. Consulte as pendências, os documentos duplicados e o histórico. Nas próximas execuções, apenas novidades ou complementos devem atualizar o catálogo.

## Organização prevista

```text
Organizador NF/
  Organizador.exe
  BRUTO/
  NF/
    2026/
      Notas_Fiscais_2026.xlsx
      01 - Janeiro/
      12 - Dezembro/
  DUPLICADOS/
  PENDENCIAS/
  SISTEMA/
```

Exemplo: `2026-12-05_EMPRESA_NF-001234_150,00.xml`. O sistema deverá evitar colisões, preservar a extensão e registrar o nome original. XML e PDF da mesma nota devem ter o mesmo nome-base quando possível, sem dupla contabilização.

## Planilhas

Um XLSX por ano com abas mensais padronizadas. Campos: data de emissão, número, série, emitente e destinatário, CPF/CNPJ, descrição, categoria, valores, tributos, chave de acesso, links relativos para XML/PDF, data de processamento e status. Valores monetários numéricos; identificadores como texto para preservar zeros à esquerda. O catálogo interno será a fonte de verdade; o Excel será uma projeção recuperável. A preservação de dados inseridos manualmente será definida antes da implementação.

## Segurança e confiabilidade

- XML tem prioridade; PDF é complementar ou fonte alternativa quando a extração for confiável. PDF digitalizado e modelos não reconhecidos devem ir para revisão até que exista suporte validado.
- Chave de acesso identifica a nota; SHA-256 identifica bytes idênticos. Identidades alternativas exigem evidência suficiente; conflitos não são resolvidos por aproximação.
- Nunca apagar documentos automaticamente nem sobrescrever arquivos diferentes. Validar o destino antes de remover uma cópia da entrada; preservar rastreabilidade e recuperar interrupções.
- XML e PDF complementares não são duplicatas fiscais.
- Planilhas bloqueadas, arquivos incompletos e erros de leitura devem gerar pendências recuperáveis.
- A validação local não comprova autorização ou situação fiscal atual na SEFAZ.
- Dados fiscais, bancos, logs reais e planilhas geradas nunca devem ser enviados ao GitHub público.

## Arquitetura técnica

C# / .NET LTS; Core independente da interface; Application para casos de uso; Infrastructure para SQLite, XML, PDF (PdfPig) e Excel (ClosedXML); Desktop WPF; CLI para execução headless. Testes automatizados e CI Windows. Dependências serão validadas antes da distribuição.

Interface Corporate Dark: preto azulado #10141C, azul grafite #1B2431, azul acinzentado #26354A, azul corporativo #315E91 e cinza claro #D1D5DB. Sem neon, com ajuda contextual e aba Como funciona. Mudanças de direção artística exigem aprovação do responsável pelo projeto.

## Entrega e validação

A versão 1.0 só poderá ser considerada estável após testes de XML/PDF, extração monetária, duplicidades, períodos retroativos, integridade XLSX, falhas e recuperação, segurança, desempenho e execução em Windows limpo sem SDK instalado. Usar dados sintéticos e repetir operações para verificar idempotência. Nenhuma garantia de ausência total de bugs é feita.

## Roadmap

- [ ] Fundação técnica e testes de domínio
- [ ] Motor de leitura e identificação fiscal
- [ ] Catálogo SQLite e organização recuperável
- [ ] Excel anual com abas mensais
- [ ] Interface Windows Corporate Dark e modo headless
- [ ] Manual integrado, testes de integração e distribuição

API e SaaS são possibilidades futuras, não requisitos atuais. O objetivo agora é um desktop independente e estável.
