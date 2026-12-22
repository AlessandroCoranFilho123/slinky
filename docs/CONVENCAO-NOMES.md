# Convenção de nomes e uniformidade de projetos

Checklist de renomeação/rebranding da família Slinky (Notes, Finance, Hibernate,
Wallpaper e futuros projetos). Use antes, durante e depois de qualquer mudança de
nome.

## Regra de grafia

| Onde | Formato | Exemplo |
|---|---|---|
| Repositório no GitHub | kebab-case minúsculo | `slinky-notes` |
| Diretório local / solução / csproj / namespace / executável | PascalCase sem espaço | `SlinkyNotes` |
| Aplicação (janela, manifest, menu Iniciar, README, site) | nome + espaço | `Slinky Notes` |

O nome de exibição tem espaço; diretório, namespaces, executável e paths NÃO têm.

## 0. Antes de começar

- [ ] Grafia exata confirmada (ex.: "Slinky Notes", com espaço; "SlinkyNotes" sem espaço em identificadores)
- [ ] Nome antigo e novo anotados, com todas as variantes (maiúsculas, minúsculas, kebab, PascalCase)
- [ ] Política definida para documentos históricos: manter nomes da época ou atualizar tudo?
- [ ] Slug real do GitHub anotado para NÃO ser substituído por engano
- [ ] Backup / branch de trabalho criada

## 1. Identidade e marca

- [ ] Nome de exibição da aplicação (com espaço)
- [ ] Nome técnico (diretório, solução, projetos, namespace, executável)
- [ ] Monograma / sigla
- [ ] Slogan / tagline
- [ ] Logo master + variantes (clara, escura, monocromática)
- [ ] Ícone do app: `.ico` multi-frame + todos os tamanhos MRT
- [ ] Favicon / apple-touch-icon / ícones PWA
- [ ] Imagem social (Open Graph 1280×640)
- [ ] Paleta de cores e tipografia
- [ ] Copyright / titular legal
- [ ] Domínio principal e e-mails

## 2. GitHub

- [ ] Nome do repositório (`slinky-<projeto>`)
- [ ] Descrição e campo "website"
- [ ] Topics
- [ ] README: título, badges, links, screenshots
- [ ] Imagem de preview social do repositório
- [ ] Releases: título, tag, assets, notas
- [ ] Actions: nomes dos workflows, artefatos, caches, secrets/vars
- [ ] Environments e regras de branch
- [ ] Pacotes publicados (NuGet / GHCR)
- [ ] Dependabot config e PRs abertos
- [ ] CODEOWNERS, templates de issue/PR
- [ ] GitHub Pages / domínio customizado
- [ ] LICENSE
- [ ] URL do remote local (`git remote -v`)
- [ ] URLs de clone em docs e site
- [ ] Tags publicadas: nunca mover
- [ ] Handle do usuário/organização
- [ ] FUNDING / sponsors

## 3. Código e solução

- [ ] Pasta raiz do repositório
- [ ] Solução (`.sln`/`.slnx`) e caminhos internos
- [ ] Nomes dos `.csproj` e das assemblies
- [ ] `RootNamespace` / namespace de todos os arquivos
- [ ] `using` / referências entre projetos
- [ ] XAML: `x:Class`, `xmlns:local`, `App.xaml`
- [ ] `InternalsVisibleTo`
- [ ] Nome do executável e `AssemblyName`
- [ ] Strings de UI: títulos de janela, diálogos, About, mensagens de erro
- [ ] Mutex, pipes, chaves de IPC, env vars, chaves de registro e `LocalSettings`
- [ ] Pastas de dados, prefixos de arquivos temporários, nome de logs/`crash.log`
- [ ] Extensões de arquivo próprias e formatos
- [ ] Nome do comando CLI e aliases
- [ ] Projetos de teste e namespaces de teste
- [ ] Prefixos de temporários nos testes
- [ ] `PublishProfiles` e `launchSettings`
- [ ] `.editorconfig` / `.gitignore` (ordem das exceções)
- [ ] Recursos de localização (`.resw`) e strings
- [ ] Instalador: display name em "Aplicativos e recursos", upgrade code, chaves de desinstalação
- [ ] `ProgId` de associação de arquivos, `AppUserModelID`, URI scheme
- [ ] Serviços, tarefas agendadas, regras de firewall, credenciais
- [ ] Banco de dados / connection strings (sem credenciais)
- [ ] Telemetria / analytics

## 4. Pacote MSIX

- [ ] `<Identity Name>` (manter GUID para atualizar no lugar)
- [ ] `DisplayName` / `Description`
- [ ] `Publisher` / `PublisherDisplayName`
- [ ] `Version` (OBRIGATÓRIO subir a cada mudança de conteúdo)
- [ ] AUMID
- [ ] Package Family Name
- [ ] Associações de arquivo no manifesto
- [ ] Assets: tiles, logos, splash, badge, `.ico`
- [ ] Scripts de instalação e nome padrão do `.cer` (derivar, nunca fixar versão/plataforma)
- [ ] Subject do certificado (`CN=... Release`)
- [ ] Local de instalação
- [ ] Atualização sobre versão antiga / `ForceUpdateFromAnyVersion`
- [ ] Versões antigas em `WindowsApps`

## 5. Windows / máquina

- [ ] `Get-AppxPackage` (nome, versão)
- [ ] `Get-AppxPackageManifest` (`DisplayName`, `Executable`)
- [ ] Menu Iniciar e busca
- [ ] Caches do Windows Search (`AppCache*.txt`, `filtertrie`) + índice reconstruído
- [ ] "Abrir com": `OpenWithList`, `Applications\<Nome>.exe`, `MRUList`
- [ ] `ApplicationAssociationToasts`
- [ ] Chaves de desinstalação no registro
- [ ] Jump lists e itens recentes
- [ ] Atalhos fixados na barra de tarefas / menu Iniciar / desktop
- [ ] Certificados
- [ ] Tarefas agendadas, serviços, firewall
- [ ] Pastas em `LOCALAPPDATA` / `APPDATA` / `PROGRAMDATA`
- [ ] Variáveis de ambiente (usuário e máquina)
- [ ] Entradas no `PATH`
- [ ] Apps padrão por extensão
- [ ] Credential Manager
- [ ] Fontes de Event Log
- [ ] Pasta de crash dumps
- [ ] Gerenciador de Tarefas / inicialização
- [ ] Nome do processo e título da janela
- [ ] Lista "Aplicativos instalados" (ARP)

## 6. Site / deploy

- [ ] Projeto no Vercel: nome e slug
- [ ] Domínio e subdomínios (produção, preview, alias)
- [ ] Registros DNS e SSL
- [ ] Variáveis de ambiente do deploy
- [ ] Analytics (nome da propriedade)
- [ ] `<title>`, meta description, canonical, OG/Twitter
- [ ] `manifest.json` (PWA `name`/`short_name`)
- [ ] `robots.txt` e `sitemap.xml`
- [ ] Search Console / Bing Webmaster
- [ ] Links sociais e mailto
- [ ] Chaves de `localStorage` / cookies
- [ ] URLs de API, CORS
- [ ] Deploy hooks / secrets
- [ ] Links do site para o GitHub e do GitHub para o site
- [ ] Favicon e logo do site

## 7. Documentação

- [ ] README (título e prosa)
- [ ] `docs/README.md` (índice completo)
- [ ] `AGENTS.md` / `CLAUDE.md`
- [ ] `RELEASE-NOTES.md`
- [ ] CHANGELOG
- [ ] LICENSE
- [ ] CONTRIBUTING / CODE_OF_CONDUCT / SECURITY
- [ ] Badges e URLs de shields
- [ ] Documentos históricos (decisão aplicada)
- [ ] Screenshots e dimensões documentadas
- [ ] Versões citadas como atuais
- [ ] Exemplos de comando
- [ ] Instalação MSIX, AUMID e nomes de certificado
- [ ] Todos os links relativos resolvem

## 8. CI/CD

- [ ] Nomes dos workflow files e `name:`
- [ ] Paths de csproj/solução
- [ ] Nomes de artefatos
- [ ] Cache keys
- [ ] Subject do certificado efêmero
- [ ] Nomes de assets da release
- [ ] Secrets / vars / environments
- [ ] Matriz de plataformas
- [ ] Imagens Docker e tags
- [ ] Package IDs NuGet
- [ ] Esquema de versão e padrão de tag
- [ ] Título/corpo da release

## 9. Testes e qualidade

- [ ] Nomes de projetos e assemblies de teste
- [ ] Namespaces de teste
- [ ] Prefixos de pastas temporárias
- [ ] Scripts de automação (busca de janela por nome, process name, AUMID, display name)
- [ ] Fixtures / snapshots
- [ ] Dados de teste
- [ ] Caminhos de cobertura
- [ ] Worktrees/baselines antigos removidos
- [ ] Suíte completa + build + pacote + launch

## 10. Verificação final

- [ ] `git grep -i '<nome antigo>'` classificado (só URL/slug legítimo)
- [ ] Sem substituições duplas (`SlinkySlinky`, `SlinkyNotesNotes`, etc.)
- [ ] Nenhum arquivo rastreado com nome antigo
- [ ] Links de docs/site válidos
- [ ] Índice de docs completo
- [ ] Versão do manifest = versão citada em AGENTS
- [ ] Encoding/BOM/CRLF preservados
- [ ] Build limpo `--no-incremental`
- [ ] Testes headless e de integração passando
- [ ] MSIX assinado, instalado e aberto
- [ ] Busca do Windows sem nome antigo
- [ ] README com capturas atuais
- [ ] `git status` limpo

## Armadilhas já observadas

- Substituição global ingênua destrói o slug do GitHub. Proteja `github.com/<owner>/<slug>`.
- Mesma identidade + mesma versão + conteúdo diferente = `0x80073CFB`. Suba a versão do pacote.
- XAML inconsistente no `obj/` gera pacote que crasha no startup (`0xc000027b`, offset `0x39dce5`). Limpe e recompile `--no-incremental` após qualquer falha do XamlCompiler.
- `GetWindowRect` inclui borda invisível e mostra desktop nas capturas. Use `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)`.
- Windows Search mantém o nome antigo em caches (`DeviceSearchCache`, `ConstraintIndex`) mesmo depois de reinstalar. Limpe os caches e reinicie `SearchHost`/`StartMenuExperienceHost`; se preciso, reconstrua o índice como admin.
- Scripts de instalação com nome de `.cer` fixo (versão/plataforma antiga) quebram silenciosamente. Derive do pacote.
- `@()` do PowerShell achata array aninhado de um elemento: cuidado em tabelas de substituição com um único par.
