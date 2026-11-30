# Roteiro de Testes Manuais — Gestão de Demandas

Passo a passo prático para testar todo o sistema ponta a ponta quando você voltar.

## 0. Subir localmente (se não estiver rodando)

Abra 2 terminais na pasta do projeto (`C:\Users\Kauhan\Projetos\GestaoDemandas`):

```powershell
# Terminal 1 — Backend API (http://localhost:5097)
cd backend
dotnet run --project src/GestaoDemandas.Api --launch-profile http
```

```powershell
# Terminal 2 — Frontend Angular (http://localhost:4200)
cd frontend
$env:API_URL='http://localhost:5097'
npx ng serve --port 4200 --proxy-config proxy.conf.js
```

Acesse: **http://localhost:4200**

> **Login inicial da Gestora (já configurado no seu `dotnet user-secrets` local):**
> - **E-mail:** `gestora@local.dev`
> - **Senha provisória:** `Aa1-yG02iIy3vBUl` *(no primeiro acesso o sistema vai exigir trocar para uma senha definitiva)*

---

## 1. Autenticação, Troca de Senha e Layout

- [ ] Tente entrar com senha errada → deve exibir mensagem genérica e não logar.
- [ ] Entre com `gestora@local.dev` e a senha provisória → deve cair direto em `/trocar-senha`.
- [ ] Teste tentar digitar `/` na barra do navegador antes de trocar → deve continuar travado em `/trocar-senha`.
- [ ] Defina uma senha forte acompanhando a checklist ao vivo → deve liberar a página **Início**.
- [ ] Recarregue a página (`F5`) → deve continuar logado (sessão renovada pelo cookie HttpOnly).
- [ ] Role páginas longas → confirme que a **barra superior fica sempre fixa** e só o conteúdo interno rola.
- [ ] Clique no ícone de **lua/sol** na barra superior (ou na tela de login) → alterne para **Modo Escuro**, navegue por Dashboard, Kanban, Calendário e Detalhe do ticket e recarregue (`F5`) para confirmar que a preferência permanece salva.

---

## 2. Filiais, Expediente aos Sábados e Feriados (Gestora)

1. Abra **Filiais** no menu lateral.
2. Clique em **+ Nova filial** e crie 3 filiais:
   - **Filial Centro:** use o atalho **Seg–Sex + Sáb** (sábado 08:00–12:00).
   - **Filial Norte:** use **Seg–Sex** (sem sábado).
   - **Filial Sul:** personalize algum horário (ex.: sábado até 13:00).
3. Na **Filial Centro**, adicione uma **Data sem expediente** (ex.: um feriado próximo) e confira que ela aparece formatada na lista; teste remover outra data.
4. Teste renomear uma filial e desativar/reativar uma filial.

---

## 3. Usuários (Gestora)

1. Abra **Usuários** no menu lateral.
2. Clique em **+ Novo usuário** e crie pelo menos 2 funcionários (ex.: **Ana** na Filial Centro e **Bruno** na Filial Norte).
   - Use o botão **Gerar senha forte** e anote a senha provisória gerada para entrar como eles depois!
3. Teste editar o nome/filial de um usuário, filtrar por filial/situação e redefinir senha.
4. Confirme que o botão de desativar fica desabilitado na própria conta da Gestora.

---

## 4. Modelos Recorrentes + Prévia ao Vivo + "Gerar agora" (Gestora)

1. Abra **Modelos** no menu lateral e clique em **+ Novo modelo**.
2. Preencha título (ex.: *Conferência diária de caixa*), prioridade, responsável (**Ana — Filial Centro**), frequência **Diária**, marque **Somente dias úteis** e prazo **Fim do expediente do dia**.
3. **Antes de salvar**, olhe o painel direito **Próximas 5 gerações**:
   - Confira que ele **inclui sábado** (com prazo às 12:00, fim do expediente de sábado da Filial Centro!) e **pula domingo** e o feriado cadastrado.
4. Troque o responsável para **Bruno — Filial Norte** e observe a prévia recalcular ao vivo pulando sábado!
5. Salve o modelo, teste **Pausar / Ativar**, **Reatribuir** e clique em **Gerar agora**:
   - Na 1ª vez deve gerar os tickets devidos (se já passou o início do expediente do dia).
   - Clicando em **Gerar agora** novamente, deve mostrar **0 tickets gerados** (idempotência — nunca duplica).

---

## 5. Tickets: Criar, Editar, Reatribuir, Cancelar e Reabrir (Gestora)

1. Abra **Tickets** e clique em **+ Novo ticket**.
2. Crie um ticket **com prazo** (para hoje/amanhã) atribuído à **Ana** e outro **sem prazo** (deixe o campo Prazo vazio) atribuído à **Ana**.
3. Crie um ticket atribuído ao **Bruno**.
4. Teste os filtros (busca por código `TK-…` ou título, status, prioridade, filial, responsável, somente atrasados) e aperte `F5` → os filtros devem persistir na URL.
5. Abra o detalhe de um ticket, teste **Editar** e **Reatribuir** para outro funcionário (confira que a filial atualiza automaticamente e o **Histórico de auditoria** registra antes → depois com os nomes).
6. Teste **Cancelar ticket** (com motivo obrigatório) em um ticket aberto.

---

## 6. Fluxo do Funcionário: Minha Fila, Descrição, Comentários, "O que foi feito", Ajuste de Horários e Isolamento

1. Clique em **Sair** (canto superior direito) e entre como **Ana** (usando a senha provisória anotada no passo 3; troque a senha no primeiro acesso).
2. Observe o menu lateral: **Filiais**, **Usuários** e **Modelos** não aparecem; aparece **Minha fila**.
3. Tente acessar `/filiais`, `/usuarios` ou `/modelos` pela barra do navegador → redirecionado para `/`.
4. Tente colar na URL o `/tickets/<id-do-ticket-do-Bruno>` → deve exibir **Ticket não encontrado** (isolamento 404).
5. Em **Minha fila**, clique diretamente sobre o card de um ticket (ou no botão **Detalhes**) → deve abrir o detalhe exibindo a **Descrição** completa.
6. No detalhe do ticket, execute o ciclo completo:
   - Clique em **Iniciar** → escreva um texto em **Comentários e andamento** e clique em **Registrar comentário** (ou `Ctrl+Enter`) → recarregue a página (`F5`) e confirme que o comentário permanece salvo com seu nome e horário.
   - Teste **Sinalizar impedimento** (informe um motivo) → **Retomar**.
   - Clique em **Finalizar** → deve abrir o diálogo obrigatório **"O que foi feito"** (botão **Concluir ticket** fica desabilitado enquanto estiver vazio ou com menos de 3 caracteres); preencha o relato do que foi executado e confirme.
   - Confira o card em destaque verde **"O que foi feito"** logo abaixo da **Descrição** e o registro na **Auditoria**.
7. Ainda no detalhe do ticket concluído, clique em **Ajustar horários**, altere o horário de início para alguns minutos antes com um motivo e salve → confira toda a linha do tempo na **Auditoria** (Criado → Iniciado → Impedimento → Retomado → Finalizado → Horários ajustados).
8. Volte como **Gestora**, abra o mesmo ticket, veja a descrição, o relato **"O que foi feito"** e adicione também um comentário de andamento da gestão.

---

## 7. Kanban, Calendário e Dashboard

1. **Kanban (`/kanban`):**
   - Como funcionária, arraste um cartão de *Aberto* → *Em andamento* → *Em impedimento* (deve abrir o diálogo pedindo motivo) → *Em andamento* → *Concluído* (deve abrir o diálogo obrigatório **"O que foi feito"**).
   - Como gestora, filtre por filial e arraste um cartão de *Concluído* → *Em andamento* (deve abrir o diálogo de **Reabrir** pedindo motivo).
2. **Calendário (`/calendario`):**
   - Confira os tickets com prazo aparecendo nas datas certas, alterne entre **Mês** e **Semana** e verifique os tickets sem prazo no painel lateral **Sem prazo definido**.
3. **Dashboard (`/dashboard`):**
   - Como gestora: confira os 6 KPIs (incluindo **Tempo médio corrido** e **Tempo útil líquido**), gráfico de rosca por status, **Principais motivos de impedimento**, **Desempenho por filial** e **Desempenho por responsável**, além dos filtros (`7 dias`, `30 dias`, `Tudo`, filial e responsável).
   - Como funcionária: confirme que aparecem apenas os números próprios (sem filtros/quebras de equipe).

---

## 8. Verificação Automatizada Completa (1 comando)

Para rodar **todos** os testes de regressão (backend + frontend + cobertura + auditoria de pacotes + Playwright E2E + gitleaks):

```powershell
# Feche os terminais dev (backend/frontend) antes de rodar o verificar.ps1
cd C:\Users\Kauhan\Projetos\GestaoDemandas\backend
powershell -ExecutionPolicy Bypass -File .\scripts\verificar.ps1
```

---

## 9. Deploy no Render (Free)

Quando quiser publicar na nuvem, siga a seção **"Deploy no Render (Free)"** no [README.md](./README.md) usando o `render.yaml` e o `Dockerfile` já prontos na raiz do repositório.
