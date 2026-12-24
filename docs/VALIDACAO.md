# Protocolo de validação

## Primeira etapa

O projeto usa .NET 10 LTS. O teste inicial é um executável de verificação sem bibliotecas externas, para reduzir dependências; xUnit permanece previsto para testes estruturados posteriores.

Com o SDK instalado, na raiz do repositório:

```powershell
dotnet build src/NF.Core/NF.Core.csproj -c Release
dotnet run --project tests/NF.Core.Tests -c Release
```

O processo deve terminar com código zero e todas as verificações aprovadas. A validação estrutural da chave NF-e/NFC-e não substitui verificação fiscal oficial.

## Portões de entrega

1. Compilação Release sem avisos.
2. Testes de domínio e extração com dados sintéticos.
3. Testes de integração de arquivos e catálogo, incluindo repetição e conflitos.
4. Testes de geração, leitura e integridade de XLSX.
5. Testes de falhas de escrita, bloqueios e recuperação.
6. Testes de segurança, volume e desempenho.
7. Testes da interface e distribuição autocontida em Windows limpo.

Não há release estável enquanto algum portão obrigatório estiver pendente ou reprovado. Registrar resultados efetivamente executados, sem presumir sucesso.
