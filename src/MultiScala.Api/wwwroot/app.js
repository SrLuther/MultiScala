const root = document.querySelector('#app');
const state = { user: null, page: 'overview', employees: [], departments: [], schedules: [], schedule: null, search: '' };
const icons = { overview: '◫', employees: '♙', departments: '▦', schedules: '▣' };
const api = async (path, options = {}) => {
  const response = await fetch(path, { credentials: 'same-origin', ...options, headers: { ...(options.body ? { 'Content-Type': 'application/json' } : {}), ...(options.headers || {}) } });
  if (response.status === 204) return null;
  const type = response.headers.get('content-type') || '';
  const data = type.includes('json') ? await response.json() : await response.text();
  if (!response.ok) throw new Error(data?.error || `Não foi possível concluir a operação (${response.status}).`);
  return data;
};
const send = (path, method, payload) => api(path, { method, ...(payload === undefined ? {} : { body: JSON.stringify(payload) }) });
const safe = value => String(value ?? '');
const initials = name => safe(name).trim().split(/\s+/).slice(0, 2).map(part => part[0] || '').join('').toUpperCase() || 'MS';
const listOf = value => Array.isArray(value) ? value : Array.isArray(value?.items) ? value.items : [];
const esc = value => safe(value).replace(/[&<>"']/g, char => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[char]);
const current = new Date();
const monthName = month => new Intl.DateTimeFormat('pt-BR', { month: 'long' }).format(new Date(2025, month - 1, 1));
const dateLabel = iso => { const date = new Date(`${iso}T12:00:00`); return Number.isNaN(date.valueOf()) ? safe(iso) : new Intl.DateTimeFormat('pt-BR').format(date); };

function brand() { return `<div class="brand brand-logo-wrap"><img class="brand-logo" src="/assets/multiscala-logo.png" alt="Logomarca oficial do MultiScala, em azul e branco" width="1536" height="1024"></div>`; }
function toast(message, isError = false) {
  let region = document.querySelector('.toast-region');
  if (!region) { region = document.createElement('div'); region.className = 'toast-region'; region.setAttribute('role', 'status'); region.setAttribute('aria-live', 'polite'); document.body.append(region); }
  const item = document.createElement('div'); item.className = `toast${isError ? ' error' : ''}`; item.textContent = message; region.append(item); setTimeout(() => item.remove(), 4200);
}
function showMessage(container, message, kind = 'error') { container.innerHTML = `<p class="message ${kind}">${esc(message)}</p>`; }

async function start() {
  if (location.pathname.replace(/\/$/, '') === '/public') return renderPublic();
  try {
    const status = await api('/api/status');
    try { state.user = await api('/api/auth/me'); } catch { state.user = null; }
    if (!state.user) return renderAuth(Boolean(status.configured));
    await renderApp();
  } catch (error) {
    root.innerHTML = `<section class="loading-card"><span class="brand-mark">M</span><h2>Não foi possível conectar ao MultiScala</h2><p>${esc(error.message)}</p><button class="button" id="retry">Tentar novamente</button></section>`;
    document.querySelector('#retry').addEventListener('click', start);
  }
}

function renderAuth(configured) {
  root.innerHTML = `<div class="auth-wrap"><aside class="auth-aside">${brand()}<div class="hero-copy"><span class="eyebrow">Organização clara, equipe alinhada</span><h1>Escalas que fazem o trabalho fluir.</h1><p>Planeje jornadas, organize equipes e compartilhe escalas publicadas com simplicidade.</p></div><div class="auth-foot">MultiScala · versão 0.3.0 · Seus dados permanecem locais.</div></aside><section class="auth-panel"><div class="auth-card"><div class="mobile-brand">${brand()}</div><span class="eyebrow">${configured ? 'Área administrativa' : 'Primeiro acesso'}</span><h2>${configured ? 'Boas-vindas de volta' : 'Vamos configurar o MultiScala'}</h2><p class="subtle">${configured ? 'Entre com sua conta administrativa para continuar.' : 'Crie a conta Master e defina a identidade da empresa. Esta configuração é feita uma única vez.'}</p><div id="auth-message"></div><form id="auth-form">${configured ? `<div class="field"><label for="username">Usuário Master</label><input id="username" name="username" autocomplete="username" required autofocus></div>` : `<div class="field"><label for="masterName">Nome do Master</label><input id="masterName" name="masterName" autocomplete="name" required autofocus></div><div class="field"><label for="companyName">Nome da empresa</label><input id="companyName" name="companyName" required></div><div class="field"><label for="databasePath">Pasta do banco de dados <span class="subtle">(opcional)</span></label><input id="databasePath" name="databasePath" placeholder="Padrão seguro do aplicativo" autocomplete="off"></div>`}<div class="field"><label for="password">${configured ? 'Senha' : 'Senha do Master (mínimo de 12 caracteres)'}</label><input id="password" name="password" type="password" minlength="${configured ? '1' : '12'}" autocomplete="${configured ? 'current-password' : 'new-password'}" required></div><button class="button full" type="submit">${configured ? 'Entrar no MultiScala' : 'Criar ambiente e continuar'}</button></form><p class="auth-foot">A administração é protegida por autenticação. A consulta pública exibe apenas escalas publicadas.</p></div></section></div>`;
  document.querySelector('#auth-form').addEventListener('submit', async event => {
    event.preventDefault(); const form = new FormData(event.currentTarget); const button = event.currentTarget.querySelector('button'); button.disabled = true; button.textContent = 'Aguarde…';
    try {
      if (configured) await send('/api/auth/login', 'POST', { username: form.get('username'), password: form.get('password') });
      else await send('/api/setup', 'POST', { masterName: form.get('masterName'), companyName: form.get('companyName'), password: form.get('password'), ...(form.get('databasePath') ? { databasePath: form.get('databasePath') } : {}) });
      state.user = await api('/api/auth/me'); toast(configured ? 'Acesso realizado.' : 'Configuração inicial concluída.'); await renderApp();
    } catch (error) { showMessage(document.querySelector('#auth-message'), error.message); button.disabled = false; button.textContent = configured ? 'Entrar no MultiScala' : 'Criar ambiente e continuar'; }
  });
}

function navItem(key, title) { return `<button class="nav-button${state.page === key ? ' active' : ''}" data-page="${key}" aria-current="${state.page === key ? 'page' : 'false'}"><span class="nav-icon" aria-hidden="true">${icons[key]}</span>${title}</button>`; }
async function loadData() {
  const results = await Promise.allSettled([api('/api/employees'), api('/api/departments'), api('/api/schedules')]);
  state.employees = results[0].status === 'fulfilled' ? listOf(results[0].value) : [];
  state.departments = results[1].status === 'fulfilled' ? listOf(results[1].value) : [];
  state.schedules = results[2].status === 'fulfilled' ? listOf(results[2].value) : [];
  return results.filter(item => item.status === 'rejected').map(item => item.reason.message);
}
async function renderApp() {
  const errors = await loadData();
  root.innerHTML = `<div class="layout"><aside class="sidebar">${brand()}<p class="nav-label">Espaço de trabalho</p><nav class="nav-list" aria-label="Navegação principal">${navItem('overview', 'Visão geral')}${navItem('employees', 'Colaboradores')}${navItem('departments', 'Setores')}${navItem('schedules', 'Escalas')}</nav><div class="side-bottom"><div class="userline"><span class="avatar">${esc(initials(state.user?.username))}</span><span><strong>${esc(state.user?.username || 'Usuário')}</strong><small>${esc(state.user?.role || 'Administração')}</small></span></div><button class="nav-button" id="logout"><span class="nav-icon">↪</span>Sair da conta</button></div></aside><div class="main-area"><header class="topbar"><div class="crumb">MultiScala <strong id="crumb-title">Visão geral</strong></div><div class="top-actions"><a class="button ghost" href="/public" target="_blank" rel="noopener">↗ Consulta pública</a></div></header><main class="content" id="page-content"></main></div></div>`;
  document.querySelectorAll('[data-page]').forEach(button => button.addEventListener('click', () => { state.page = button.dataset.page; renderPage(); }));
  document.querySelector('#logout').addEventListener('click', logout);
  if (errors.length) toast(`Alguns dados não carregaram: ${errors[0]}`, true);
  renderPage();
}
function pageHead(eyebrow, title, description, actions = '') { return `<div class="page-head"><div><span class="eyebrow small">${eyebrow}</span><h1>${title}</h1><p>${description}</p></div><div class="head-actions">${actions}</div></div>`; }
function stat(title, value, note, icon) { return `<article class="card stat"><div class="stat-top"><span>${title}</span><span class="stat-icon" aria-hidden="true">${icon}</span></div><div class="stat-value">${value}</div><div class="stat-note">${note}</div></article>`; }
function renderPage() {
  const target = document.querySelector('#page-content'); if (!target) return;
  const names = { overview: 'Visão geral', employees: 'Colaboradores', departments: 'Setores', schedules: 'Escalas' };
  document.querySelector('#crumb-title').textContent = names[state.page];
  document.querySelectorAll('[data-page]').forEach(button => { button.classList.toggle('active', button.dataset.page === state.page); button.setAttribute('aria-current', button.dataset.page === state.page ? 'page' : 'false'); });
  if (state.page === 'overview') return renderOverview(target);
  if (state.page === 'employees') return renderEmployees(target);
  if (state.page === 'departments') return renderDepartments(target);
  renderSchedules(target);
}
function renderOverview(target) {
  const published = state.schedules.filter(item => item.status === 'published').length;
  const draft = state.schedules.filter(item => item.status !== 'published').length;
  target.innerHTML = `${pageHead('Painel de controle', 'Visão geral', 'Acompanhe a estrutura da equipe e a situação das escalas.', `<button class="button" id="quick-generate">＋ Gerar escala</button>`)}<section class="grid stats-grid" aria-label="Resumo">${stat('Colaboradores ativos', state.employees.filter(item => item.active !== false).length, 'na equipe cadastrada', '♙')}${stat('Setores', state.departments.filter(item => item.active !== false).length, 'organizados no sistema', '▦')}${stat('Escalas publicadas', published, 'disponíveis para consulta', '✓')}${stat('Rascunhos', draft, 'aguardando revisão', '◷')}</section><section class="grid two-col"><article class="card"><div class="card-head"><div><h2>Equipe recente</h2><p>Colaboradores cadastrados no MultiScala</p></div><button class="button ghost" data-goto="employees">Ver equipe</button></div>${employeeTable(state.employees.slice(0, 6))}</article><article class="card"><div class="card-head"><div><h2>Escalas recentes</h2><p>Rascunhos e publicações</p></div><button class="button ghost" data-goto="schedules">Ver todas</button></div>${scheduleList(state.schedules.slice(0, 5))}</article></section>`;
  document.querySelector('#quick-generate').addEventListener('click', () => { state.page = 'schedules'; renderPage(); openGenerateModal(); });
  target.querySelectorAll('[data-goto]').forEach(button => button.addEventListener('click', () => { state.page = button.dataset.goto; renderPage(); }));
}
function employeeTable(items) {
  if (!items.length) return `<div class="empty"><strong>Nenhum colaborador cadastrado</strong>Adicione pessoas para começar a planejar as escalas.<br><button class="button secondary" data-empty="employee">Cadastrar colaborador</button></div>`;
  return `<div class="table-wrap"><table><thead><tr><th>Colaborador</th><th>Setor</th><th>Jornada semanal</th><th>Situação</th></tr></thead><tbody>${items.map(person => `<tr><td><div class="person"><span class="avatar">${esc(initials(person.name))}</span><span><strong>${esc(person.name)}</strong><small>${esc(person.id)}</small></span></div></td><td>${esc(person.departmentName || departmentName(person.departmentId))}</td><td>${formatMinutes(person.weeklyMinutes)}</td><td><span class="pill ${person.active === false ? 'gray' : ''}">${person.active === false ? 'Inativo' : 'Ativo'}</span></td></tr>`).join('')}</tbody></table></div>`;
}
function scheduleList(items) {
  if (!items.length) return `<div class="empty"><strong>Suas escalas aparecerão aqui</strong>Gere um rascunho mensal para iniciar.</div>`;
  return `<div class="activity">${items.map(item => `<div class="activity-item"><span class="activity-dot"></span><p><strong>${esc(monthName(item.month))} de ${esc(item.year)}</strong> · ${esc(item.departmentName || departmentName(item.departmentId) || 'Todos os setores')}<small>${item.status === 'published' ? 'Publicado' : 'Rascunho'} · criado em ${dateLabel(item.createdAt || '')}</small></p></div>`).join('')}</div>`;
}
function departmentName(id) { return state.departments.find(item => item.id === id)?.name || '—'; }
function formatMinutes(minutes) { const total = Number(minutes); if (!Number.isFinite(total)) return '—'; return `${Math.floor(total / 60)}h${String(total % 60).padStart(2, '0')}`; }
function renderEmployees(target) {
  const filtered = state.employees.filter(item => safe(item.name).toLocaleLowerCase('pt-BR').includes(state.search.toLocaleLowerCase('pt-BR')));
  target.innerHTML = `${pageHead('Equipe', 'Colaboradores', 'Gerencie os dados essenciais da equipe.', `<button class="button" id="add-employee">＋ Novo colaborador</button>`)}<div class="card"><div class="toolbar"><input class="search" id="search" type="search" aria-label="Pesquisar colaboradores" placeholder="Pesquisar por nome…" value="${esc(state.search)}"><span class="subtle">${filtered.length} pessoa(s)</span></div>${employeeTable(filtered)}</div>`;
  document.querySelector('#search').addEventListener('input', event => { state.search = event.target.value; renderEmployees(target); document.querySelector('#search').focus(); document.querySelector('#search').setSelectionRange(state.search.length, state.search.length); });
  document.querySelector('#add-employee').addEventListener('click', () => openEmployeeModal());
  target.querySelector('[data-empty="employee"]')?.addEventListener('click', () => openEmployeeModal());
}
function renderDepartments(target) {
  target.innerHTML = `${pageHead('Estrutura', 'Setores', 'Organize as equipes por área de trabalho.', `<button class="button" id="add-department">＋ Novo setor</button>`)}<div class="grid" style="grid-template-columns:repeat(auto-fit,minmax(235px,1fr))">${state.departments.length ? state.departments.map(department => `<article class="card"><div class="card-head"><span class="stat-icon">▦</span><span class="pill ${department.active === false ? 'gray' : ''}">${department.active === false ? 'Inativo' : 'Ativo'}</span></div><h2 style="margin:0 0 6px;font-size:17px">${esc(department.name)}</h2><p class="subtle">${state.employees.filter(person => person.departmentId === department.id && person.active !== false).length} colaborador(es) ativo(s)</p><div class="actions-row"><button class="button ghost" data-edit-department="${esc(department.id)}">Editar nome</button></div></article>`).join('') : `<article class="card empty"><strong>Nenhum setor criado</strong>Cadastre setores para organizar a equipe.</article>`}</div>`;
  document.querySelector('#add-department').addEventListener('click', () => openDepartmentModal());
  target.querySelectorAll('[data-edit-department]').forEach(button => button.addEventListener('click', () => openDepartmentModal(state.departments.find(item => item.id === button.dataset.editDepartment))));
}
function renderSchedules(target) {
  const choices = state.departments.map(item => `<option value="${esc(item.id)}">${esc(item.name)}</option>`).join('');
  target.innerHTML = `${pageHead('Planejamento', 'Escalas', 'Gere rascunhos mensais e publique os validados.', `<button class="button" id="generate">＋ Gerar escala</button>`)}<div class="card"><div class="toolbar"><label class="field" style="margin:0;min-width:180px"><span class="subtle">Setor</span><select id="filter-department"><option value="">Todos os setores</option>${choices}</select></label><span class="subtle">${state.schedules.length} escala(s)</span></div>${state.schedules.length ? `<div class="table-wrap"><table><thead><tr><th>Período</th><th>Setor</th><th>Colaboradores</th><th>Situação</th><th>Ações</th></tr></thead><tbody>${state.schedules.map(item => `<tr><td><strong>${esc(monthName(item.month))} ${esc(item.year)}</strong></td><td>${esc(item.departmentName || departmentName(item.departmentId) || 'Todos os setores')}</td><td>${new Set((item.entries || []).map(entry => entry.employeeId)).size}</td><td><span class="pill ${item.status === 'published' ? '' : 'gold'}">${item.status === 'published' ? 'Publicado' : 'Rascunho'}</span></td><td><button class="button ghost" data-open-schedule="${esc(item.id)}">Pré-visualizar</button>${item.status !== 'published' ? ` <button class="button secondary" data-publish="${esc(item.id)}">Publicar</button>` : ''}</td></tr>`).join('')}</tbody></table></div>` : `<div class="empty"><strong>Nenhuma escala por enquanto</strong>Gere um rascunho mensal. A geração não altera outras escalas existentes.</div>`}<p class="notice">A versão inicial gera padrões 5×2. Dimensionamento por turno, feriados, férias e validação trabalhista completa ainda não estão disponíveis.</p></div>`;
  document.querySelector('#generate').addEventListener('click', openGenerateModal);
  target.querySelectorAll('[data-open-schedule]').forEach(button => button.addEventListener('click', () => openSchedule(button.dataset.openSchedule)));
  target.querySelectorAll('[data-publish]').forEach(button => button.addEventListener('click', () => publishSchedule(button.dataset.publish)));
}

function modal(title, body, submitLabel, onSubmit) {
  const back = document.createElement('div'); back.className = 'modal-backdrop'; back.setAttribute('role', 'presentation');
  back.innerHTML = `<section class="modal" role="dialog" aria-modal="true" aria-labelledby="modal-title"><div class="modal-head"><h2 id="modal-title">${esc(title)}</h2><button class="icon-button" type="button" aria-label="Fechar">×</button></div><form>${body}<div class="actions-row"><button class="button ghost cancel" type="button">Cancelar</button><button class="button" type="submit">${esc(submitLabel)}</button></div></form></section>`;
  document.body.append(back); const close = () => back.remove(); back.querySelector('.icon-button').addEventListener('click', close); back.querySelector('.cancel').addEventListener('click', close); back.addEventListener('click', event => { if (event.target === back) close(); }); back.querySelector('form').addEventListener('submit', async event => { event.preventDefault(); const submit = back.querySelector('[type="submit"]'); submit.disabled = true; try { await onSubmit(new FormData(event.currentTarget), close); } catch (error) { toast(error.message, true); submit.disabled = false; } }); back.querySelector('input,select')?.focus(); return back;
}
function openDepartmentModal(department = null) {
  modal(department ? 'Editar setor' : 'Novo setor', `<div class="field"><label for="department-name">Nome do setor</label><input id="department-name" name="name" required maxlength="100" value="${esc(department?.name || '')}"></div>`, 'Salvar setor', async (form, close) => { if (department) await send(`/api/departments/${encodeURIComponent(department.id)}`, 'PUT', { name: form.get('name'), active: department.active !== false }); else await send('/api/departments', 'POST', { name: form.get('name') }); close(); toast('Setor salvo.'); await refresh(); });
}
function openEmployeeModal() {
  if (!state.departments.length) { toast('Cadastre um setor antes de adicionar colaboradores.', true); state.page = 'departments'; renderPage(); return; }
  modal('Novo colaborador', `<div class="form-grid"><div class="field span-2"><label for="employee-name">Nome completo</label><input id="employee-name" name="name" required maxlength="120"></div><div class="field span-2"><label for="employee-department">Setor</label><select id="employee-department" name="departmentId" required>${state.departments.filter(item => item.active !== false).map(item => `<option value="${esc(item.id)}">${esc(item.name)}</option>`).join('')}</select></div><div class="field span-2"><label for="employee-hours">Jornada semanal em horas</label><input id="employee-hours" type="number" name="weeklyHours" min="1" max="80" step="0.25" value="42" required></div></div>`, 'Cadastrar colaborador', async (form, close) => { await send('/api/employees', 'POST', { name: form.get('name'), departmentId: form.get('departmentId'), weeklyMinutes: Math.round(Number(form.get('weeklyHours')) * 60) }); close(); toast('Colaborador cadastrado.'); await refresh(); });
}
function openGenerateModal() {
  const year = current.getFullYear(), month = current.getMonth() + 1;
  modal('Gerar escala mensal', `<div class="form-grid"><div class="field"><label for="schedule-month">Mês</label><select id="schedule-month" name="month">${Array.from({ length: 12 }, (_, i) => `<option value="${i+1}" ${month === i+1 ? 'selected' : ''}>${esc(monthName(i+1))}</option>`).join('')}</select></div><div class="field"><label for="schedule-year">Ano</label><input id="schedule-year" type="number" name="year" value="${year}" min="2020" max="2100" required></div><div class="field span-2"><label for="schedule-department">Setor</label><select id="schedule-department" name="departmentId"><option value="">Todos os setores</option>${state.departments.filter(item => item.active !== false).map(item => `<option value="${esc(item.id)}">${esc(item.name)}</option>`).join('')}</select></div></div><p class="notice">Será criado um rascunho 5×2 para colaboradores ativos. Escalas existentes não serão sobrescritas. Confirme as regras e a cobertura antes de publicar.</p>`, 'Criar rascunho', async (form, close) => { const departmentId = form.get('departmentId'); await send('/api/schedules/generate', 'POST', { year: Number(form.get('year')), month: Number(form.get('month')), ...(departmentId ? { departmentId } : {}) }); close(); toast('Rascunho gerado. Revise antes de publicar.'); await refresh(); });
}
async function openSchedule(id) {
  try { const schedule = await api(`/api/schedules/${encodeURIComponent(id)}`); state.schedule = schedule; renderScheduleModal(schedule); } catch (error) { toast(error.message, true); }
}
function renderScheduleModal(schedule) {
  const entries = Array.isArray(schedule.entries) ? schedule.entries : [];
  const people = [...new Set(entries.map(item => item.employeeId))].map(id => entries.find(item => item.employeeId === id));
  const month = Number(schedule.month), year = Number(schedule.year); const firstDay = new Date(year, month - 1, 1).getDay(); const dayCount = new Date(year, month, 0).getDate();
  const cells = ['Dom','Seg','Ter','Qua','Qui','Sex','Sáb'].map(day => `<div class="calendar-head">${day}</div>`).join(''); let calendar = cells + Array.from({ length: firstDay }, () => '<div></div>').join('');
  for (let day = 1; day <= dayCount; day++) { const date = `${year}-${String(month).padStart(2,'0')}-${String(day).padStart(2,'0')}`; const daily = entries.filter(entry => entry.date === date); const working = daily.filter(entry => entry.status === 'work').length; calendar += `<div><span class="day-number">${day}</span>${working ? `<span class="shift">${working} trabalhando</span>` : `<span class="shift off">Folgas / sem dados</span>`}</div>`; }
  const editable = schedule.status !== 'published';
  const weekdays = ['Dom','Seg','Ter','Qua','Qui','Sex','Sáb'].map(day => `<span class="calendar-head">${day}</span>`).join('');
  const days = Array.from({ length: dayCount }, (_, index) => { const day = index + 1; return { day, date: `${year}-${String(month).padStart(2,'0')}-${String(day).padStart(2,'0')}` }; });
  const employeeCards = people.map(person => {
    const byDate = new Map(entries.filter(item => item.employeeId === person.employeeId).map(item => [item.date, item]));
    const employeeEntries = [...byDate.values()];
    const workCount = employeeEntries.filter(item => item.status === 'work').length;
    const offCount = employeeEntries.filter(item => item.status === 'off').length;
    const buttons = Array.from({ length: firstDay }, () => '<span class="day-spacer" aria-hidden="true"></span>').join('') + days.map(({ day, date }) => {
      const entry = byDate.get(date), status = entry?.status;
      const stateLabel = status === 'work' ? 'Trabalho' : status === 'off' ? 'Folga' : 'Sem marcação';
      const nextLabel = status === 'work' ? 'Folga' : 'Trabalho';
      const label = `${person.employeeName}, ${dateLabel(date)}: ${stateLabel}${editable && entry ? `. Clique para alternar para ${nextLabel}` : ''}`;
      return `<button type="button" class="day-cell ${status === 'work' ? 'is-work' : status === 'off' ? 'is-off' : 'is-empty'}" data-entry-id="${esc(entry?.id || '')}" data-status="${esc(status || '')}" ${!editable || !entry ? 'disabled' : ''} aria-label="${esc(label)}" aria-pressed="${status === 'work'}" title="${esc(label)}"><span>${day}</span><small>${status === 'work' ? 'T' : status === 'off' ? 'F' : '—'}</small></button>`;
    }).join('');
    return `<article class="person-schedule"><div class="person-schedule-head"><div class="person"><span class="avatar">${esc(initials(person.employeeName))}</span><span><strong>${esc(person.employeeName)}</strong><small>${workCount} dia(s) de trabalho · ${offCount} folga(s)</small></span></div></div><div class="employee-weekdays">${weekdays}</div><div class="employee-day-grid">${buttons}</div></article>`;
  }).join('');
  const backdrop = modal(`Pré-visualização · ${monthName(month)} ${year}`, `<p class="subtle">${esc(schedule.departmentName || departmentName(schedule.departmentId) || 'Todos os setores')} · ${people.length} colaborador(es) · ${entries.length} marcações</p><div class="calendar-grid">${calendar}</div><section class="schedule-edit-section"><div class="card-head"><div><h3>Escala por colaborador</h3><p>${editable ? 'Selecione um dia para alternar entre trabalho e folga.' : 'Escala publicada — edição indisponível.'}</p></div><div class="day-legend"><span><i class="legend-work"></i> Trabalho</span><span><i class="legend-off"></i> Folga</span></div></div>${people.length ? `<div class="employee-schedules">${employeeCards}</div>` : '<div class="empty"><strong>Esta escala não contém marcações</strong></div>'}</section>${editable ? '<div class="validation-actions"><button type="button" class="button secondary" id="validate-schedule">Validar escala</button><span class="subtle">Verificação estrutural 5×2</span></div><div id="validation-results" aria-live="polite"></div>' : ''}<p class="notice">A validação verifica somente a estrutura 5×2 em semanas completas. Ela não avalia legislação trabalhista, cobertura por turno, dimensionamento, férias ou feriados.</p>`, 'Fechar prévia', async (_, close) => close());
  backdrop.querySelectorAll('[data-entry-id]').forEach(button => button.addEventListener('click', () => toggleScheduleEntry(schedule.id, button, backdrop)));
  backdrop.querySelector('#validate-schedule')?.addEventListener('click', () => validateSchedule(schedule.id, backdrop));
}
async function toggleScheduleEntry(scheduleId, button, backdrop) {
  const entryId = button.dataset.entryId;
  if (!entryId || button.disabled) return;
  const nextStatus = button.dataset.status === 'work' ? 'off' : 'work';
  const buttons = [...backdrop.querySelectorAll('[data-entry-id]')];
  buttons.forEach(item => item.disabled = true);
  const output = backdrop.querySelector('#validation-results'); if (output) output.replaceChildren();
  try {
    await send(`/api/schedules/${encodeURIComponent(scheduleId)}/entries/${encodeURIComponent(entryId)}`, 'PATCH', { status: nextStatus });
    let updated;
    try { updated = await api(`/api/schedules/${encodeURIComponent(scheduleId)}`); }
    catch (error) { toast(`A alteração foi salva, mas não foi possível atualizar a prévia: ${error.message}`, true); buttons.forEach(item => item.disabled = false); return; }
    backdrop.remove(); renderScheduleModal(updated); toast('Dia atualizado; prévia recarregada.');
  } catch (error) {
    toast(`Não foi possível alterar este dia: ${error.message}`, true);
    buttons.forEach(item => item.disabled = false);
  }
}
async function validateSchedule(scheduleId, backdrop) {
  const button = backdrop.querySelector('#validate-schedule'); const output = backdrop.querySelector('#validation-results');
  button.disabled = true; button.textContent = 'Validando…'; output.innerHTML = '<p class="message">Verificando a estrutura 5×2…</p>';
  try {
    const validation = await send(`/api/schedules/${encodeURIComponent(scheduleId)}/validate`, 'POST');
    const issues = Array.isArray(validation.issues) ? validation.issues : [];
    const title = validation.isValid ? 'Estrutura 5×2 aprovada' : 'Ajustes necessários na estrutura 5×2';
    const issueList = issues.length ? `<ul class="validation-issues">${issues.map(issue => {
      const message = typeof issue === 'string' ? issue : issue.message || issue.code || 'Conflito estrutural identificado.';
      return `<li><strong>${esc(typeof issue === 'string' ? 'aviso' : issue.severity || 'aviso')}</strong>${issue.date ? ` · ${esc(dateLabel(issue.date))}` : ''}${issue.employeeId ? ` · colaborador ${esc(issue.employeeId)}` : ''}<br>${esc(message)}</li>`;
    }).join('')}</ul>` : '<p class="subtle">Nenhum conflito estrutural foi identificado nas semanas verificadas.</p>';
    output.innerHTML = `<section class="validation-result ${validation.isValid ? 'valid' : 'invalid'}" role="status"><h3>${esc(title)}</h3><p>${Number(validation.checkedCompleteWeeks) || 0} semana(s) completa(s) verificadas · ${Number(validation.boundaryWeeksNotFullyEvaluated) || 0} semana(s) de limite não avaliadas por completo.</p>${issueList}<p class="notice">Resultado estrutural do padrão 5×2. Não equivale a validação legal ou de cobertura/dimensionamento.</p></section>`;
  } catch (error) {
    output.innerHTML = `<p class="message error" role="alert">Falha ao validar a escala: ${esc(error.message)}</p>`;
    toast(`Falha ao validar a escala: ${error.message}`, true);
  } finally { button.disabled = false; button.textContent = 'Validar novamente'; }
}
async function publishSchedule(id) {
  if (!confirm('Publicar esta escala para consulta? O rascunho será disponibilizado na página pública.')) return;
  try { await send(`/api/schedules/${encodeURIComponent(id)}/publish`, 'POST'); toast('Escala publicada para consulta.'); await refresh(); } catch (error) { toast(error.message, true); }
}
async function refresh() { await loadData(); renderPage(); }
async function logout() { try { await send('/api/auth/logout', 'POST'); } catch (error) { toast(error.message, true); } state.user = null; renderAuth(true); }

async function renderPublic() {
  root.innerHTML = `<div class="public-wrap"><header class="public-header">${brand()}<span class="pill">Consulta pública</span></header><main class="public-content"><span class="eyebrow">Escalas publicadas</span><h1>Consulte sua escala</h1><p class="subtle">Esta página exibe somente escalas oficialmente publicadas.</p><div class="toolbar"><label class="field" style="margin:0"><span class="subtle">Mês</span><select id="public-month">${Array.from({ length: 12 }, (_, i) => `<option value="${i+1}" ${current.getMonth()+1 === i+1 ? 'selected' : ''}>${esc(monthName(i+1))}</option>`).join('')}</select></label><label class="field" style="margin:0"><span class="subtle">Ano</span><input id="public-year" type="number" min="2020" max="2100" value="${current.getFullYear()}"></label><button class="button" id="public-search">Consultar</button></div><section id="public-results" class="public-table" aria-live="polite">Carregando escalas…</section><p class="auth-foot">MultiScala · versão 0.3.0</p></main></div>`;
  document.querySelector('#public-search').addEventListener('click', loadPublicSchedule); await loadPublicSchedule();
}
async function loadPublicSchedule() {
  const container = document.querySelector('#public-results'); container.textContent = 'Buscando escalas publicadas…';
  try {
    const month = Number(document.querySelector('#public-month').value), year = Number(document.querySelector('#public-year').value);
    const data = listOf(await api(`/api/public/schedules/${year}/${month}`));
    if (!data.length) { container.innerHTML = `<div class="empty"><strong>Nenhuma escala publicada para ${esc(monthName(month))} de ${year}</strong>Confira outro período ou fale com a administração da empresa.</div>`; return; }
    const entries = data.flatMap(schedule => (schedule.entries || []).map(entry => ({ ...entry, departmentName: schedule.departmentName || departmentName(schedule.departmentId) })));
    const names = [...new Set(entries.map(entry => entry.employeeName))].sort((a,b) => a.localeCompare(b, 'pt-BR'));
    container.innerHTML = `<h2 style="font-size:16px">${esc(monthName(month))} de ${year}</h2><div class="toolbar"><input class="search" id="public-filter" type="search" placeholder="Pesquisar colaborador…" aria-label="Pesquisar colaborador"></div><div class="table-wrap"><table><thead><tr><th>Colaborador</th><th>Setor</th><th>Data</th><th>Dia</th><th>Situação</th></tr></thead><tbody id="public-rows"></tbody></table></div>`;
    const drawRows = filter => { const body = document.querySelector('#public-rows'); body.replaceChildren(); entries.filter(entry => entry.employeeName.toLocaleLowerCase('pt-BR').includes(filter.toLocaleLowerCase('pt-BR'))).sort((a,b) => a.date.localeCompare(b.date) || a.employeeName.localeCompare(b.employeeName, 'pt-BR')).forEach(entry => { const tr = document.createElement('tr'); [entry.employeeName, entry.departmentName || '—', dateLabel(entry.date), new Intl.DateTimeFormat('pt-BR',{weekday:'long'}).format(new Date(`${entry.date}T12:00:00`)), entry.status === 'work' ? 'Trabalho' : 'Folga'].forEach(text => { const td = document.createElement('td'); td.textContent = text; tr.append(td); }); body.append(tr); }); };
    drawRows(''); document.querySelector('#public-filter').addEventListener('input', event => drawRows(event.target.value));
  } catch (error) { container.innerHTML = `<div class="empty"><strong>Não foi possível carregar a consulta</strong>${esc(error.message)}</div>`; }
}

start();
