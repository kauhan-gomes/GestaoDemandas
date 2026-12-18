# Roteiro de Testes Manuais — Gestão de Demandas

Passo a passo prático para validar todas as funcionalidades do sistema ponta a ponta (na URL de produção no Render ou localmente).

## 0. Acesso ao sistema

- **Produção (Render + Supabase):** `https://gestao-demandas-un65.onrender.com`
- **Localmente (opcional):**

```powershell
# Terminal 1 — Backend API (http://localhost:5097)
cd backend
dotnet run --project src/GestaoDemandas.Api --launch-profile http

# Terminal 2 — Frontend Angular (http://localhost:4200)
cd frontend
$env:API_URL='http://localhost:5097'
npx ng serve --port 4200 --proxy-config proxy.conf.js
```

---

## 1. Autenticação, Troca Voluntária de Senha, Tema e Layout

- [ ] Tente entrar com senha errada → deve exibir mensagem genérica e não autenticar.
- [ ] Entre com sua conta de **Gestora** → confirme que a logo oficial aparece na barra lateral (ou no topo no celular) e que a **barra superior permanece sempre fixa** ao rolar páginas longas.
- [ ] Clique no ícone de **chave ("Alterar senha")** na barra superior → confirme que abre `/trocar-senha` com o botão **Voltar** (sem deslogar caso desista) e checklist de requisitos ao vivo.
- [ ] Clique no ícone de **lua/sol** na barra superior → alterne entre **Modo Claro** e **Modo Escuro** e aperte `F5` para confirmar que a preferência fica salva.
- [ ] Redimensione a janela (ou abra pelo celular) → valide o menu gaveta responsivo e os cartões adaptados sem corte horizontal.

---

## 2. Filiais, Expediente aos Sábados e Feriados (Gestora)

1. Abra **Filiais** no menu lateral (ex.: **Guará**, **Orlândia** e **São Joaquim da Barra**).
2. Selecione uma filial que trabalha aos sábados → confira a grade semanal com sábado (ex.: `08:00–12:00`) e domingo fechado.
3. Adicione uma **Data sem expediente** (ex.: um feriado municipal) e confira que aparece na lista; remova em seguida se for apenas teste.

---

## 3. Usuários (Gestora)

1. Abra **Usuários** no menu lateral.
2. Clique em **+ Novo usuário** para cadastrar um funcionário vinculado a uma filial ativa:
   - Use o botão **Gerar senha forte** e copie a senha provisória para o primeiro acesso do funcionário.
3. Teste filtrar por filial e situação, editar nome/filial e confirmar que a gestora não pode desativar a própria conta.

---

## 4. Modelos Recorrentes + Checklist + Estimativa + Prévia ao Vivo (Gestora)

1. Abra **Modelos** no menu lateral e clique em **+ Novo modelo**.
2. Preencha:
   - **Título:** ex.: *Abertura e conferência de caixa*
   - **Responsável:** observe que o seletor já mostra a **lotação atual** de cada funcionário (`Livre`, `1 em execução · 2 na fila`, etc.)!
   - **Frequência:** *Diária* + **Somente dias úteis** e **Regra de prazo:** *Fim do expediente do dia*.
   - **Tempo estimado por ocorrência:** clique num atalho rápido (ex.: `30 min`) ou digite um valor entre `5` e `2400`.
   - **Checklist (subtarefas):** adicione 2 ou 3 passos (ex.: *Ligar PDV*, *Conferir fundo de troco*, *Validar bobina*).
3. Confira no painel direito **Próximas 5 gerações** as datas calculadas respeitando o expediente de sábado e feriados da filial do responsável.
4. Salve o modelo → confira nos metadados do card a quantidade de subtarefas e o tempo estimado (`Estimado: 30 min`).
5. Clique em **Gerar agora**:
   - Na 1ª execução gera os tickets devidos (já herdando o checklist e o tempo estimado!) e envia notificação para o funcionário.
   - Na 2ª execução seguida informa **0 tickets gerados** (idempotência).

---

## 5. Tickets, Lotação da Equipe, Checklist e Tempo Real (Gestora)

1. Abra **Tickets** e clique em **+ Novo ticket**.
2. Defina título, prioridade, prazo opcional, escolha um **Tempo estimado** (ex.: `1 h`) e adicione itens no **Checklist**.
3. Abra o campo **Responsável** → confira o resumo de lotação ao lado do nome/filial para escolher quem está mais livre.
4. Após criar:
   - Se o funcionário estiver com o sistema aberto em outra aba/navegador, a **Minha fila**, o **Kanban** e o **Sininho de notificações** dele atualizam **instantaneamente via SignalR** sem apertar `F5`!
5. Abra o detalhe do ticket criado:
   - Adicione ou remova uma subtarefa no card **Checklist** e veja a barra de progresso recalcular na hora.
   - Clique em **Reatribuir** → confira novamente a lotação dos demais funcionários antes de confirmar.

---

## 6. Fluxo do Funcionário: Foco Único (Pausar), Cronômetro ao Vivo, Checklist e Conclusão

1. Entre com uma conta de **Funcionário** (trocando a senha provisória no primeiro acesso).
2. Clique no **Sininho** na barra superior → veja as notificações de demandas atribuídas com contador de não lidas e clique em uma notificação para ir direto ao ticket.
3. Em **Minha fila** (tendo pelo menos 2 tickets abertos, `Ticket A` e `Ticket B`):
   - Clique em **Iniciar** no `Ticket A` → observe o **cronômetro ao vivo** (`Em execução · 0 min`) e o tempo previsto (`Previsto: 1h`).
   - Teste clicar em **Pausar** → o card ganha o selo **Pausado** e o botão muda para **Retomar foco** (o tempo pausado não conta como execução líquida).
   - Clique em **Retomar foco** no `Ticket A` e, em seguida, clique em **Iniciar** no `Ticket B` → confirme que o **`Ticket A` é pausado automaticamente** (controle de foco único: ninguém acumula 2 cronômetros rodando ao mesmo tempo!).
4. Abra o detalhe do `Ticket B`:
   - Marque os itens do **Checklist** conforme avança.
   - Registre um comentário em **Comentários e andamento** (`Ctrl + Enter`) → a gestora recebe notificação no sininho na mesma hora.
   - Teste **Sinalizar impedimento** (com motivo obrigatório) → **Retomar**.
   - Clique em **Finalizar** → preencha o relato obrigatório **"O que foi feito"** e conclua.
5. Caso precise corrigir o apontamento, clique em **Ajustar horários**, informe o motivo e confira toda a linha do tempo em **Histórico de auditoria** (incluindo eventos de `Execução pausada`, `Execução retomada`, `Ticket finalizado` e `Horários ajustados`).

---

## 7. Kanban, Calendário, Dashboard e Exportação (CSV/Excel e PDF)

1. **Kanban (`/kanban`):**
   - Confira os selos de subtarefas (`1/3`), estimativa, cronômetro ao vivo e selo `Pausado` nos cartões em andamento.
   - Arraste cartões entre as 4 colunas (*Aberto*, *Em andamento*, *Em impedimento*, *Concluído*).
2. **Calendário (`/calendario`):**
   - Alterne entre **Mês** e **Semana** e confira a coluna lateral **Sem prazo definido**.
3. **Dashboard (`/dashboard`):**
   - Confira os KPIs, incluindo **Tempo médio estimado** (com a *Carga prevista*) ao lado do **Tempo útil líquido** (que desconta fora de expediente, feriados, impedimentos **e pausas**).
   - Como gestora, confira em **Desempenho por filial** e **Desempenho por responsável** quantos tickets estão em andamento e os minutos estimados pendentes de cada pessoa.
4. **Exportação de Relatórios (`/tickets` e `/dashboard`):**
   - Em **Tickets**, aplique qualquer filtro e clique em **Exportar CSV** → abra o arquivo `tickets-AAAA-MM-DD.csv` direto no **Excel** e confirme que acentos e colunas abrem perfeitamente separados.
   - Clique em **Imprimir / PDF** tanto em **Tickets** quanto no **Dashboard** (mesmo estando no Modo Escuro) → confirme na pré-visualização de impressão que menu lateral, barra superior e filtros somem, o fundo fica branco limpo e todas as páginas aparecem sem corte.

---

## 8. Verificação Automatizada Completa (Desenvolvimento Local)

```powershell
# Feche eventuais terminais dev antes de rodar:
cd C:\Users\Kauhan\Projetos\GestaoDemandas\backend
powershell -ExecutionPolicy Bypass -File .\scripts\verificar.ps1
```
