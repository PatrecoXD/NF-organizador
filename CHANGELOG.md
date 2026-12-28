# Histórico de versões

## 1.0.0 — 2026-12-28

Primeiro lançamento público, autorizado pelo responsável do projeto.

- Aplicação Windows x64 autocontida, com interface Corporate Dark e modo headless.
- Leitura de XML NF-e/NFC-e 4.00 e DANFE textual compatível, com extração parcial quando não houver XML.
- Organização incremental por ano e mês, catálogo SQLite, SHA-256 e prevenção de duplicidade.
- Excel anual com 12 abas, filtros, subtotais, links relativos, backups e preservação de Categoria/Observações.
- Recuperação de pendências, histórico e manual integrado.

Validação anterior ao lançamento: 100 verificações aprovadas no Windows e 98 no Linux, dez reprocessamentos e lote sintético de 100 XMLs. A distribuição será publicada somente após nova aprovação da CI.

Limitações conhecidas: sem OCR, sem validação fiscal oficial ou assinatura digital completa, cobertura parcial de layouts PDF e sem homologação manual em Windows limpo com documentos representativos. Recomenda-se começar com cópias e manter backups completos. Não há atualização automática.

## Política de versões

PATCH (1.0.x): correções; MINOR (1.x.0): funcionalidades compatíveis; MAJOR (x.0.0): mudanças incompatíveis. Cada distribuição deve passar pela CI e ter notas de versão. Antes de atualizar, fechar o aplicativo e o Excel, fazer backup da pasta inteira e substituir apenas os arquivos de distribuição, preservando os dados.
