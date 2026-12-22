# Pendências — Slinky Notes

Itens conhecidos, ainda não implementados, com o motivo/limitação atual.

## 1. “Editar com Slinky Notes” no menu de contexto do Explorer

**Pedido:** clicar com o botão direito em um arquivo de texto e escolher uma ação
que abra no Slinky Notes, no lugar do verbo **Editar** do Windows (que aponta para o
Notepad).

**Por que não foi feito ainda:** um pacote MSIX não consegue substituir o verbo
`edit` registrado pelo Windows (`SystemFileAssociations\text`, `batfile`,
`cmdfile`). A alternativa correta é publicar um item próprio no menu de contexto
via `desktop:Extension Category="windows.fileExplorerContextMenus"` +
`IExplorerCommand` (COM server empacotado). Isso exige:

- uma DLL/COM host `IExplorerCommand` no pacote (com `DllGetClassObject`);
- registro `windows.comServer` e `windows.fileExplorerContextMenus` no manifesto;
- assinatura do pacote com a DLL (mesmo certificado);
- teste em Windows 10 e 11 (o menu clássico e o novo menu do 11 renderizam
  extensões de forma diferente).

**Decisão:** pendente de implementação; não bloqueia as correções de 08/12.

## 2. Associação de `.bat` / `.cmd`

O MakeAppx rejeita essas extensões em `windows.fileTypeAssociation`
(`Applications can't register for the ".bat" file type association`). Um item de
menu de contexto próprio (item 1) também resolveria esse caso, desde que use o
executável/ativação correta do Slinky Notes.
