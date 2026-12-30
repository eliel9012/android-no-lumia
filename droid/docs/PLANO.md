# Plano em fases

Meta: rodar apps Android no Lumia 640 (RM-1109, build 15063, 1 GB, ARM de 32 bits) sem desbloquear nem mudar o sistema,
chegando a jogos 2D como o Angry Birds clássico.

## Base
Não dá para rodar um Android inteiro (BlueStacks): app UWP não tem virtualização e 1 GB não basta. O caminho é o do Wine:
executar o código do APK e responder às chamadas do Android com o que o Windows oferece.

| Origem | Licença | O que aproveitamos |
|---|---|---|
| mediaexplorer74/AstoriaUWP | Apache 2.0 | Ideias da central, desenho de telas UWP |
| android_translation_layer (ATL) | GPL 3 | Quais classes `android.*` importam e como se comportam; código Java quando servir |
| bionic_translation (ATL) | carregador do AOSP | Carregador de bibliotecas `.so` e ponte da libc do Android |

Como parte do código vem do ATL, **o projeto fica sob GPL 3**. Em repositório privado isso não obriga nada; ao distribuir, o código vai junto.

## Fases
| Fase | Entrega | Prova de que terminou |
|---|---|---|
| 0. Base | Leitores, motor Dalvik, contrato, APK demo | Testes no Mac |
| 1. Primeiro app | Classes e telas básicas, central de apps | O APK demo abre e funciona **no Lumia** |
| 2. Prova nativa | App que carrega uma `.so` ARM e a chama | Função nativa roda no Lumia. **Decide as fases 5 e 6** |
| 3. Apps reais simples | Calculadora, notas, leitores antigos (Android 2 a 4.4) | Lista de APKs com o que abre e o que falta |
| 4. Jogos em Java | Canvas, toque, som, `SurfaceView` | Um jogo 2D sem código nativo, jogável |
| 5. Motor nativo | libc do Android, JNI, OpenGL ES sobre ANGLE, OpenSL | Jogo 2D nativo simples |
| 6. Angry Birds clássico | Ajustes para uma versão antiga (ARMv5/v7) | Uma fase jogada do início ao fim |
| 7. Rede | HTTPS, SQLite, serviços, notificações | Um cliente de API simples |

## Uber e Telegram
- **Telegram**: o app oficial tem núcleo nativo e exige versão recente. O caminho curto é o nosso Mensageiro, que já está no Lumia;
  o APK só depois das fases 5 e 7, sem garantia.
- **Uber**: depende do Google Play Services, de mapas do Google e de verificação de aparelho no servidor. Não há previsão de funcionar como APK.
  Não contornamos a verificação. Alternativa a testar: o site móvel.

## Vídeo protegido: Zapping e YouTube
- Apps de TV paga costumam usar o Widevine, do Google, que só funciona em aparelhos certificados. **Não quebramos nem contornamos DRM**,
  então esses APKs não devem tocar vídeo aqui.
- O Windows tem o próprio sistema legal, o PlayReady. Só serve se o serviço o oferecer. A verificar no Zapping, no site e com a conta do usuário.
- **YouTube**: o APK oficial depende do Google Play Services. Caminho a testar: um app nosso com o player incorporado oficial do YouTube.
  O navegador do Lumia é de 2017 e pode não dar conta.
- **TV aberta**: o RM-1109 tem sintonizador de TV digital e app próprio, sem internet.

## Google Play Services
Não portamos o do Google: é fechado e não pode ser redistribuído. Existe o **microG** (Apache 2.0, ativo em dezembro de 2026),
que refaz boa parte dele. Ele próprio é um app Android (SDK mínimo 19), então depende das fases 3 e 7.

O que dá para fazer, na ordem:
1. Responder "Play Services ausente" do jeito correto. Muitos apps seguem sem ele.
2. Peças próprias e pequenas: localização pelo GPS do Lumia e mapas em OpenStreetMap no lugar do Google Maps.
3. Notificações e login pelo código do microG, se a fase 7 permitir.

O que não muda: a verificação de aparelho (Play Integrity). O Lumia não é certificado, e não vamos fingir que é.
Apps que a exigem no servidor continuam fora, com ou sem microG.

## Google Maps e Waze: os APKs originais
O usuário quer os apps Android de verdade, não substitutos nossos. São alvos do Droid, com versões antigas:

| App | Candidato | Precisa de |
|---|---|---|
| Google Maps | 10.15.3 (2019), a última listada para Android 4.4 | Play Services (microG), OpenGL ES, rede, GPS |
| Google Maps | uma versão da época do Android 2.x | Menos Play Services; o servidor pode já não responder |
| Waze | versão antiga, a escolher pelo APK | Núcleo nativo (fase 5), OpenGL ES, rede, GPS, som |

Teste que vem antes de tudo: **o servidor ainda aceita a versão?** Dá para saber no emulador Android do Mac, sem o Lumia.
Se recusar ali, não adianta portar aquela versão. Não alteramos o APK para fingir outra versão.

Resultado em 28/12/2026, Android 9 no emulador: o Google Maps **9.77.5 é recusado** ("Update Google Maps to continue").
Faltam o 10.43.7 e o Waze 4.75.0.3. Se o 10.43.7 também for recusado, o 10.15.3 não vale o trabalho.

Fase 8, depois de 5 e 7: GPS do Lumia como LocationManager, voz, tela ligada, e as peças do microG que cada app pedir.

## Que Android o Droid imita
Android 10 inteiro não cabe: precisa do próprio kernel, e um app UWP não virtualiza. O Droid implementa a API por níveis, como o Wine faz com o Windows:
começa em 19 (4.4) e só declara um nível maior quando as funções dele estiverem prontas. Meta distante: 29 (Android 10).
A escada é conferida por `provas/` (APKs que testam a si mesmos, com gabarito tirado de um Android de verdade: 21, 24, 26 e 29)
e por `tools/precisa.py`, que diz o que um APK pede e quanto o Droid conhece.

Com o nível 29, o alvo de Maps e Waze passa a ser uma **versão recente de 32 bits**, que o servidor não deve recusar por idade.
Continuam necessários: núcleo nativo, OpenGL ES, rede e microG. O APK entra pelo navegador do Lumia ou pelo cabo, aberto na central do Droid.
Limites: 1 GB de memória e apps só de 64 bits, que não rodam neste processador em modo de 32.

## Riscos
1. O UWP do telefone pode negar memória executável, ou o núcleo pode não aceitar código ARM (não Thumb). A fase 2 responde.
2. O Android antigo passa `float` em registradores comuns; o Windows usa os de ponto flutuante. Cada função precisa de adaptador.
3. Sem JIT, código Java pesado será lento. Medir na fase 1.
4. Memória: cerca de 1 GB no aparelho, com limite menor por app.

APKs: só os que o usuário tiver. Não baixamos de sites piratas.
