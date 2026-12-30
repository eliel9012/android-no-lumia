# Android no Lumia

Como colocamos a **Play Store e o Google Maps de verdade** para rodar em um Lumia 640 de 1 GB, com Windows 10 Mobile, sem trocar o sistema nem desbloquear o bootloader. Aqui estão o passo a passo, as ferramentas USB que fizemos para o Mac e o Droid, nosso experimento próprio.

*In short: how we got the real Google Play Store and Google Maps running on a 1 GB Lumia 640 with Windows 10 Mobile, using [Megler](https://github.com/Computershik73/megler-w10m). This repository has the guide, our USB tools for the Mac and our own experimental Dalvik runtime. English summary at the end.*

## De quem é cada parte

| Parte | Autoria | Papel |
|---|---|---|
| [Megler](https://github.com/Computershik73/megler-w10m) (GPL 3) | Computershik73 | **É ele que roda os apps Android**, com o código ARM deles direto no processador |
| [Interop Tools](https://github.com/InteropTools/InteropTools) | InteropTools | Libera no telefone as permissões de que o Megler precisa |
| `ferramentas/` | este repositório | Arquivos e capturas do Lumia pelo USB, e análise de APKs |
| `droid/` | este repositório | Protótipo próprio, parado desde que o Megler funcionou |

Este repositório não distribui o Megler, o Interop Tools nem APKs de terceiros. Baixe cada um na página do autor.

## O que funcionou

Aparelho: Lumia 640 Dual SIM DTV (RM-1109), 1 GB de memória, Windows 10 Mobile 10.0.15063, Megler 0.1.0.1029. Relato de uso em 28/12/2026, sem medições.

| App | Resultado |
|---|---|
| Google Play Store | Abre, aceita a conta Google e instala apps. É lenta |
| Google Maps, instalado pela Play Store | Funciona, com boa qualidade |
| Waze | Ainda não testado |

Outros aparelhos e apps: [tabela de compatibilidade do Megler](https://megler-reports.github.io/).

## Passo a passo

O desbloqueio altera permissões do sistema e o Interop Tools não tem mais suporte do autor. Faça backup antes; o risco é seu.

1. **Modo de desenvolvedor**, no telefone: Configurações > Atualização e segurança > Para desenvolvedores.
2. **Interop Tools:** instale e, em *Unlock*, ligue o *interop unlock*, o *Interop/Cap Unlock* e o *New Capability Engine Unlock*.
3. **Reinicie o telefone.** Sem isso o Windows recusa os apps com o erro `0x80070005`.
4. **Megler:** baixe `Megler.cer` e o pacote `_ARM.appx` da mesma versão. Copie os dois para Downloads, toque no certificado para instalar e depois no pacote.
5. **Primeira abertura:** ele baixa o Google Play Services e a Play Store e compila o código deles. Deixe o Megler na frente, com a tela acesa, até a mensagem de compilação sumir. Se você sair, a compilação para.
6. **Reinicie de novo**, abra só a Play Store e entre com a sua conta. Preferimos uma conta secundária.
7. **Instale um app por vez** e espere a compilação de cada um antes de abrir.

O guia oficial, sempre mais atual, é o [START.md do Megler](https://github.com/Computershik73/megler-w10m/blob/megler/docs/START.md).

### O que aprendemos

- **Cartão de memória:** deixe o Megler e os apps dele no telefone. Há relato de travamento com eles no cartão.
- **Depois de instalado, o Megler pode ficar fechado.** Cada app Android vira um app separado do Windows, com bloco próprio.
- **Instalar pelo PC:** com o SDK 10.0.15063, `WinAppDeployCmd install -file App.appx -ip 127.0.0.1` funciona pelo cabo USB. O Megler, que tem 450 MB, estourou o tempo; pelo telefone deu certo.
- **`0x800705B4` nem sempre é falha:** é só o tempo do instalador. Confira com `WinAppDeployCmd list -ip 127.0.0.1` depois de um minuto.

## Ferramentas

Precisam de Python 3. As duas primeiras são para Mac com Apple Silicon e usam a libusb (`brew install libusb`). Deixe o telefone desbloqueado.

```bash
python3 ferramentas/lumia_mtp.py ls "SD/"
```

| Arquivo | O que faz |
|---|---|
| `lumia_mtp.py` | Lista, procura, baixa e envia arquivos pelo USB. Nunca substitui um arquivo existente |
| `lumia_shots.py` | Copia as capturas de tela do telefone |
| `precisa.py` | Mostra o que um APK pede ao Android e quanto disso o Droid conhece |

Testados no aparelho: `ls` e `put` do `lumia_mtp.py`. `get` e `find` ainda não foram.

## Droid

Um motor Dalvik em C#, dentro de um app UWP comum, para abrir APKs simples **sem nenhum desbloqueio**. Lê o APK, executa o bytecode e desenha as telas com controles do Windows.

- **Situação:** protótipo. Os 112 testes passam no Mac, com dois APKs nossos. Não abre apps que dependem de código nativo, e não há teste confirmado no aparelho.
- **Testes:** `sh droid/tests/run.sh`, com o SDK do .NET.
- **Plano:** [droid/docs/PLANO.md](droid/docs/PLANO.md).

## Limites

Não há aqui nada para burlar DRM, verificação de aparelho ou compra de apps. Apps que exigem aparelho certificado podem não funcionar.

## English summary

- **[Megler](https://github.com/Computershik73/megler-w10m) runs the Android apps.** It is a third-party GPL 3 project and is not redistributed here.
- **Confirmed by the owner of the phone** (Lumia 640 RM-1109, 1 GB, build 15063, Megler 0.1.0.1029): Play Store sign-in and app installs, and Google Maps. No measurements were taken.
- **Steps:** developer mode; Interop Tools with all three unlocks; restart; install `Megler.cer` and the ARM package; keep Megler in front while it compiles; restart; sign in; install one app at a time.
- **`ferramentas/`** has our USB file and screenshot tools for the Mac. **`droid/`** is our paused Dalvik prototype: its 112 tests pass on a Mac, and it has no confirmed run on a phone.

## Licença

GPL 3 (veja [LICENSE](LICENSE)). O Droid usa ideias do AstoriaUWP (Apache 2.0) e do Android Translation Layer (GPL 3).

Android, Google Play e Google Maps são marcas do Google; Lumia e Windows, da Microsoft. Projeto independente, sem ligação com elas.
