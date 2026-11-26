# Crosshair Free

Mira sobreposta para jogos no Windows, inspirada no Crosshair X. Projeto pessoal, sem fins comerciais.

## Download

Baixe a versão mais recente em **[Releases](https://github.com/kayobitencourt/crosshair-free-x/releases/latest)**. O `.zip` traz o `CrosshairFree.exe`.

## Como usar

1. Extraia o `.zip` e abra o `CrosshairFree.exe`. Não precisa instalar nada, porque ele usa o .NET Framework 4.8, que já vem no Windows 10 e 11.
2. Se o Windows mostrar "O Windows protegeu o computador", clique em **Mais informações → Executar assim mesmo**. Isso aparece porque o app não tem assinatura digital.
3. O editor abre e a mira já aparece no centro da tela.
4. Fechar o editor não fecha o app: ele continua rodando perto do relógio (bandeja). Para sair, use o botão direito no ícone → **Sair**.

### Atalhos padrão
Você pode trocar todos em **Atalhos → Configurar atalhos…**.

| Atalho | Ação |
|---|---|
| Ctrl+Shift+F1 | Mostrar/ocultar a mira |
| Ctrl+Shift+F2 / F4 | Próxima / anterior mira salva |
| Ctrl+Shift+F3 | Abrir o editor |

### Dicas
- Use o jogo em **tela cheia sem bordas** ou janela. Em tela cheia *exclusiva*, nenhum overlay comum aparece por cima.
- Se a mira não cair exatamente no centro da mira do jogo, ajuste com **Ajuste horizontal/vertical**.
- "Esconder ao mirar" usa o botão direito do mouse. No Roblox o botão direito gira a câmera, então deixe desligado.
- Configurações ficam em `%AppData%\CrosshairFree\settings.json`.

## Funções
- Editor com prévia ao vivo: linhas (comprimento, espessura, espaço central, estilo T), ponto (quadrado/redondo), círculo, cor, opacidade, contorno.
- Imagem PNG própria como mira.
- Miras salvas (galeria) e códigos para compartilhar (`CHF1-...`).
- Esconder ao mirar e "bloom" (a mira abre ao atirar).
- Escolha de monitor, deslocamento X/Y, iniciar com o Windows.
- **Mostrar só quando estiver jogando**: a mira some fora do jogo. Conta como jogo uma janela em tela cheia ou um jogo dos perfis.
- **Perfis por jogo**: cada `.exe` tem a sua mira, e ela troca sozinha quando o jogo entra em foco.
- **Atalhos configuráveis**.
- **Backup**: exporta e importa todas as miras, perfis e imagens num arquivo `.json`.
- **Aviso de atualização**: consulta as Releases do GitHub e mostra um botão quando sai uma versão nova. O app nunca baixa nada sozinho.

## Como funciona
A mira é uma janela transparente, sempre por cima, que o mouse atravessa. Ela não injeta nada no jogo e não lê a memória dele. Os botões do mouse são lidos com `GetAsyncKeyState`, sem hooks.

## Compilar
No Windows, com o [.NET SDK](https://dotnet.microsoft.com/download) instalado:
```
dotnet build -c Release
```
O executável fica em `bin\Release\net48\CrosshairFree.exe`.

## Publicar uma versão
O GitHub Actions compila a cada push. Para publicar uma Release com o `.exe` e o `.zip`:

- **Pelo site:** aba **Actions** → **Build** → **Run workflow** → digite a versão (ex.: `0.3.0`) → **Run workflow**.
- **Pelo terminal:** `git tag v0.3.0` e depois `git push origin v0.3.0`.

## Arquivos (`src/`)
- `Renderer.cs`: desenha a mira pixel a pixel.
- `OverlayForm.cs`: janela transparente da mira.
- `App.cs`: bandeja, atalhos, mouse, jogo em foco, perfis e salvamento.
- `EditorForm.cs`, `Dialogs.cs` e `UiKit.cs`: editor, diálogos e componentes do tema escuro.
- `Crosshair.cs` e `Settings.cs`: dados e configurações.
- `Backup.cs` e `Updater.cs`: backup e verificação de versão nova.
