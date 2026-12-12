# 54. Checklist: interface sem cara de IA

Documento do projeto de 2026-12-12 (REQ-208). Serve de régua para revisar e escrever qualquer texto ou tela do jogo. A auditoria da interface atual é o REQ-209 e a edição dos textos é o REQ-210; este arquivo só define os sinais e as regras.

## Origem e limites

- Base: a página pública da Wikipedia [Wikipedia:Signs of AI writing](https://en.wikipedia.org/wiki/Wikipedia:Signs_of_AI_writing), do WikiProject AI Cleanup. Ela descreve sinais de texto de chatbot em verbetes. Aqui os sinais foram adaptados a botões, dicas, títulos, avisos, glossário, tutorial e mensagens de status de um jogo.
- A página é um guia descritivo, não uma regra. Ela mesma avisa que um sinal isolado não prova nada e que corrigir só os sinais não resolve o problema de fundo. Vale o mesmo aqui: o objetivo é texto específico e com voz de jogo, não só texto sem palavras proibidas.
- Os sinais 1 a 10, 12, 14, 15, 17 e a parte de travessão do 16 vêm da página, adaptados ao jogo. Os sinais 11 (explicar o óbvio), 13 (título repetido no texto), 19 (rodapé de instrução), 20 (simetria de template), o separador "·" do 16 e o ícone em todo título do 18 são padrões de UI vindos do bom senso de interface, e não constam da página. As palavras e as frases em inglês citadas na página foram trazidas para o equivalente em português.
- A página lista os sinais em inglês. O jogo tem pt-BR e en: o checklist vale para os dois idiomas, e a versão boa precisa existir nos dois.
- Os exemplos "ruim" são inventados para ilustrar o padrão. Não são trechos do jogo.
- Não há contagem de ocorrências nem índice de "nota de IA". O checklist é qualitativo.

## Como usar

1. Leia o texto em voz alta. Se soa como manual, folheto ou atendente, procure o sinal.
2. Um sinal solto é aviso. Dois ou mais no mesmo texto é revisão obrigatória.
3. A versão boa sempre diz algo específico do jogo (um número, um nome de sala, uma consequência). Se a frase serviria para qualquer jogo, está genérica.
4. Corrigir um sinal não pode apagar informação que o jogador precisa. Primeiro decida se a informação é necessária; se for, mantenha curta e específica.

## Regra já aprovada (REQ-207)

**Instrução de controle óbvia não vai em dica nem em janela.** Isso inclui "ESC fecha", "clique fora fecha", "clique em outra sala para trocar", "esquerdo pinta, direito apaga" e parentes. Ela fica só no tutorial (quando é ensinada ao jogador no momento certo) e no glossário "Dicas e menu". Aprovada pelo desenvolvedor em 2026-12-12.

---

## A. Conteúdo e tom do texto

### 1. Importância inflada

- **Como reconhecer:** a frase diz que algo é "essencial", "crucial", "fundamental" ou "o coração da colônia" sem dar um fato.
- **Ruim:** "A Rainha é o pilar fundamental da colônia e desempenha um papel crucial."
- **Bom:** "A Rainha bota um ovo a cada 8 s. Sem ela, a colônia só encolhe."
- **Regra:** troque o adjetivo de importância por um número, uma consequência ou um nome. Se não houver fato para pôr no lugar, apague a frase.

### 2. Gerúndio de fechamento

- **Como reconhecer:** a frase termina com "...garantindo", "...promovendo", "...contribuindo para", "...refletindo", "...potencializando" e acrescenta um sentido que ninguém pediu.
- **Ruim:** "Escava túneis novos, garantindo a expansão contínua do formigueiro."
- **Bom:** "Escava um túnel novo a cada 12 s."
- **Regra:** a frase termina no fato. Gerúndio que só comenta o fato sai.

### 3. Vocabulário de IA

- **Como reconhecer:** palavras de efeito seguidas, como "robusto", "vibrante", "intrincado", "aprimorar", "potencializar", "otimizar", "fomentar", "essencial", "valioso", "ecossistema", "jornada", "paisagem" (no sentido abstrato). Uma palavra isolada pode ser coincidência; várias juntas são sinal forte. A página também nota que a lista muda com o tempo, então a lista abaixo não é fechada.
- **Ruim:** "Aprimore seu ecossistema de forma robusta e otimize a jornada da sua colônia."
- **Bom:** "Mais formigas, mais comida. Cave."
- **Regra:** use a palavra que uma pessoa diria na mesa: "melhorar", "mais rápido", "mais forte". Se a palavra é de folheto, troque.

### 4. Evitar o verbo simples

- **Como reconhecer:** "funciona como", "serve como", "possui", "oferece", "apresenta", "configura-se" no lugar de "é" e "tem".
- **Ruim:** "O depósito funciona como um local de armazenamento de recursos."
- **Bom:** "O depósito guarda a comida."
- **Regra:** "é", "tem", "guarda", "come". Verbo curto e concreto.

### 5. Paralelismo "não só X, mas também Y" e "não é X, é Y"

- **Como reconhecer:** "não apenas... mas também...", "mais do que um X, é um Y", "não é só... é...", "X em vez de Y" em tom de slogan.
- **Ruim:** "Não é apenas uma sala: é o coração da sua colônia."
- **Bom:** "Sala de cultivo: 4 canteiros de fungo."
- **Regra:** diga o que a coisa é. Contraste só quando o jogador realmente pode confundir as duas coisas.

### 6. Regra de três

- **Como reconhecer:** três adjetivos, três verbos ou três benefícios em fila, para parecer completo.
- **Ruim:** "Rápida, forte e incansável."
- **Bom:** "Carrega 3 folhas por viagem."
- **Regra:** um fato vale mais que três adjetivos. Se são mesmo três coisas distintas (três recursos, três salas), liste-as como dados, não como slogan.

### 7. Frase de transição e de fecho

- **Como reconhecer:** "Além disso,", "Vale ressaltar que", "É importante notar que", "Em resumo,", "Em suma,", "Por fim,", "No geral,". A página cita também as conclusões que repetem a ideia central do parágrafo.
- **Ruim:** "Vale ressaltar que a água é essencial. Em resumo, mantenha o nível alto."
- **Bom:** "Sem água, as cultivadoras param. Mantenha o nível acima de 30."
- **Regra:** em interface não há "parágrafo". Corte a conexão e deixe cada frase falar sozinha. Texto de aviso não termina com resumo.

### 8. Ressalva e aviso didático

- **Como reconhecer:** "Lembre-se de que", "Tenha em mente que", "É recomendável", "Convém", "Atenção:" em tudo.
- **Ruim:** "Lembre-se de que é recomendável manter formigas suficientes antes de expandir."
- **Bom:** "Poucas operárias para tanto túnel."
- **Regra:** diga o problema em vez de dar o conselho. Reserve "Atenção" para o que realmente quebra a partida.

### 9. Atribuição vaga

- **Como reconhecer:** "dizem que", "segundo especialistas", "os jogadores costumam", "muitos preferem".
- **Ruim:** "Os jogadores mais experientes costumam priorizar o cultivo."
- **Bom:** (sem a frase, ou) "Cultivo primeiro: fungo é o que não acaba."
- **Regra:** o jogo é o narrador. Ele afirma ou cala; não cita autoridades.

### 10. Preâmbulo, bajulação e oferta de ajuda

- **Como reconhecer:** frases do chatbot que acabaram no texto: "Claro!", "Ótima escolha!", "Parabéns pela decisão!", "Espero ter ajudado", "Deseja mais alguma coisa?", "Aqui está".
- **Ruim:** "Ótima escolha! Sua colônia agora está ainda mais forte!"
- **Bom:** "+1 Escavadora" (ou o som e o efeito de compra, sem frase).
- **Regra:** feedback de compra e de conquista é efeito, número e som. Elogio genérico não entra. Quando houver voz de personagem, ela é a da Rainha, não a de um assistente.

### 11. Explicar o óbvio

- **Como reconhecer:** o texto diz o que a tela já mostra ou o que o jogador acabou de fazer (nome do botão repetido na dica, "Clique aqui para...", "Esta janela mostra...").
- **Ruim:** "Clique no botão Cavar para ativar a ferramenta de cavar."
- **Bom:** "Cavar: 1 bloco a cada 3 s por escavadora." (a dica traz o dado, não o gesto)
- **Regra:** a dica acrescenta o que o botão não mostra: efeito, custo, limite. É a regra do REQ-207 ampliada para qualquer texto: não se escreve o que a tela já diz.

### 12. Tom de manual e de atendente

- **Como reconhecer:** frase em segunda pessoa formal e cortês demais: "Para prosseguir, selecione...", "Caso deseje...", "Pedimos desculpas pelo inconveniente", "Por favor, aguarde".
- **Ruim:** "Caso deseje continuar, selecione a opção desejada no menu abaixo."
- **Bom:** "Continuar" (o botão já basta).
- **Regra:** voz de jogo: direta, curta e com personalidade de formigueiro. Nada de "caso deseje", "por favor", "gostaríamos". O botão é o verbo.

## B. Vocabulário e títulos

### 13. Título que se repete no texto

- **Como reconhecer:** o título e a primeira frase dizem a mesma coisa; o texto abre com o nome da janela.
- **Ruim:** Título "Berçário". Texto: "O Berçário é a sala onde ficam os ovos."
- **Bom:** Título "Berçário". Texto: "Ovos chocam em 20 s. Capacidade: 12."
- **Regra:** o corpo começa onde o título termina.

### 14. Título em "X e Y", "Desafios e Perspectivas"

- **Como reconhecer:** cabeçalhos em par, abstratos, de relatório ("Visão geral", "Desafios e oportunidades", "Recursos e benefícios", "Próximos passos").
- **Ruim:** "Recursos e Benefícios"
- **Bom:** "Comida" (e a lista do que existe).
- **Regra:** nome concreto da coisa. A página cita esse padrão ("Awards and recognition", "Challenges and Legacy") como sinal.

### 15. Títulos em Caixa Alta e Em Maiúsculas Em Todas As Palavras

- **Como reconhecer:** tudo em maiúscula, ou todas as palavras com inicial maiúscula (a página cita o segundo caso nos títulos).
- **Ruim:** "MELHORIAS DISPONÍVEIS PARA SUA COLÔNIA" / "Melhorias Disponíveis Para Sua Colônia"
- **Bom:** "Melhorias"
- **Regra:** em títulos, frases e textos corridos, maiúscula só na inicial da frase e nos nomes próprios. **Exceção aprovada (2026-12-12):** a caixa alta é estilo do jogo nos rótulos curtos de UI (botão, aba, selo, menu: "AMBIENTES", "EM DIA", "VER NA ÁRVORE") e não conta como sinal. Fora desses rótulos, nada de Maiúsculas Em Todas As Palavras.

## C. Símbolos, pontuação e marcação

### 16. Travessão e separadores de frase

- **Como reconhecer:** travessão (— ou –) no lugar de vírgula, dois-pontos ou ponto; "·", "|" ou "•" separando frases inteiras (não rótulos curtos). A página trata o travessão como sinal fraco que só vale junto de outros, e nota que modelos mais novos já o evitam; o separador "·" é do bom senso de UI.
- **Ruim:** "Escavadora — rápida · barata · confiável"
- **Bom:** "Escavadora: 12 de custo, 1 bloco a cada 3 s."
- **Regra:** use ponto ou dois-pontos. "·" só entre rótulos de dado (ex.: "Nv 3 · 12/20") e nunca para ligar frases.

### 17. Marcação de chat vazando

- **Como reconhecer:** asteriscos, `#`, `---`, crase, listas com traço, aspas curvas e apóstrofos misturados aos retos, negrito demais na prosa. A página lista isso como sinal de markup (e o Markdown colado como o mais inequívoco).
- **Ruim:** "**Atenção:** a *Rainha* está `sem comida`."
- **Bom:** "A Rainha está sem comida." (a ênfase vem da cor ou do ícone da UI, não de símbolo no texto)
- **Regra:** nenhum símbolo de marcação aparece no texto final. Negrito só se o texto rico da UI o aplicar de propósito e com pouca frequência.

### 18. Emoji e ícone em todo título

- **Como reconhecer:** emoji no início de títulos e itens de lista, ou um ícone decorativo em cada título e subtítulo. A página cita o emoji em título como sinal; o ícone repetido é do bom senso de UI.
- **Ruim:** "🐜 Colônia / 🍄 Cultivo / ⚔️ Defesa"
- **Bom:** ícone só onde ele ajuda a achar a coisa (o mesmo da sala no mapa); título sem enfeite.
- **Regra:** sem emoji de fonte do sistema. Ícone só quando identifica algo que existe no jogo, e nunca um por título só por simetria.

## D. Estrutura de tela

### 19. Rodapé de instrução

- **Como reconhecer:** uma faixa fixa no pé da janela com as teclas e os cliques, repetida em toda tela.
- **Ruim:** "Esquerdo seleciona · Direito cancela · ESC fecha"
- **Bom:** nenhum rodapé. O que ensina vai ao tutorial e ao glossário.
- **Regra:** consequência direta do REQ-207. Se a tela precisa de rodapé para ser entendida, o problema é a tela.

### 20. Simetria e densidade de template

- **Como reconhecer:** todo painel com o mesmo esqueleto (título, subtítulo, descrição, três linhas de dados, botão), listas verticais com cabeçalho em linha ("**Nome:** texto") e cartões de tamanho idêntico. A página cita as listas com cabeçalho inline e o padrão formulaico como sinal; a simetria de painel é bom senso de UI.
- **Ruim:** cinco janelas com a mesma moldura e o mesmo texto de ajuda no fim.
- **Bom:** cada painel mostra o que é importante naquela sala; os campos vazios somem.
- **Regra:** mostre só o que muda a decisão do jogador. Campo sem dado não ocupa lugar.

---

## Sinais fracos: não acusar sozinhos

A página alerta que alguns indícios levam a falso positivo. Vale o mesmo no jogo:

- Gramática correta e texto formal não são sinal de IA.
- Palavra de transição isolada ("Além disso") em um texto de lore longo não é sinal por si; o problema é o excesso e o vício.
- Texto de tutorial claro e completo não é sinal. O sinal é explicar o óbvio ou repetir o que a tela diz.

## Lista de conferência rápida

- [ ] A frase traz um fato (número, nome, consequência)?
- [ ] Algum adjetivo de importância ("essencial", "crucial", "fundamental") sobrou?
- [ ] Há gerúndio de fechamento, "Além disso" ou "Em resumo"?
- [ ] Há "não só... mas também" ou "não é X, é Y"?
- [ ] Há três itens em fila só por ritmo?
- [ ] O corpo repete o título?
- [ ] O texto explica gesto, tecla ou clique que o tutorial já ensina?
- [ ] Algum travessão ou "·" liga frases inteiras?
- [ ] Há emoji, markup ou caixa alta como padrão?
- [ ] Existe rodapé de instrução?
- [ ] O tom soa a manual ou a atendente ("caso deseje", "por favor")?
- [ ] A versão en tem o mesmo cuidado que a pt-BR?
