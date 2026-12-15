const form = document.querySelector('#search-form');
const monthInput = document.querySelector('#month');
const yearInput = document.querySelector('#year');
const departmentInput = document.querySelector('#department');
const employeeInput = document.querySelector('#employee');
const dateInput = document.querySelector('#date');
const timeInput = document.querySelector('#schedule-time');
const formatInput = document.querySelector('#format');
const statusBox = document.querySelector('#status');
const results = document.querySelector('#results');
const now = new Date();
let schedulesCache = [];
let loadedPeriod = null;

yearInput.value = now.getFullYear();
monthInput.value = String(now.getMonth() + 1);
document.querySelector('#footer-year').textContent = String(now.getFullYear());

async function loadPublicVersion() {
  const version = document.querySelector('#app-version');
  try {
    const response = await fetch('/api/public/version', { method: 'GET', headers: { Accept: 'application/json' }, credentials: 'omit' });
    if (!response.ok) throw new Error('Versão indisponível');
    const payload = await response.json();
    if (typeof payload?.version !== 'string' || !payload.version.trim()) throw new Error('Versão indisponível');
    version.textContent = payload.version;
  } catch {
    version.textContent = 'indisponível';
  }
}
loadPublicVersion();

const esc = value => String(value ?? '').replace(/[&<>"']/g, char => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[char]);
const monthName = month => new Intl.DateTimeFormat('pt-BR', { month: 'long' }).format(new Date(2025, month - 1, 1));
const formatDate = value => {
  const date = new Date(`${value}T12:00:00`);
  return Number.isNaN(date.valueOf()) ? String(value ?? '') : new Intl.DateTimeFormat('pt-BR').format(date);
};
const listOf = value => Array.isArray(value) ? value : Array.isArray(value?.items) ? value.items : [];
const normalizeSearch = value => String(value ?? '').toLocaleLowerCase('pt-BR').replace(/[–—−]/g, '-').replace(/\s+/g, ' ').trim();
const holidayLabels = new Map([
  ['national', 'Feriado nacional'],
  ['state', 'Feriado estadual'],
  ['municipal', 'Feriado municipal'],
  ['optional', 'Ponto facultativo'],
  ['custom', 'Feriado personalizado']
]);
const holidayMarker = '<span class="matrix-holiday-marker" aria-hidden="true">Fe</span>';

function holidaysByDate(entries) {
  const holidays = new Map();
  for (const entry of entries) {
    const name = String(entry.holidayName ?? '').trim();
    if (!name) continue;
    const label = holidayLabels.get(entry.holidayKind) ?? 'Feriado';
    if (!holidays.has(entry.date)) holidays.set(entry.date, new Set());
    holidays.get(entry.date).add(`${label}: ${name}`);
  }
  return holidays;
}

function setStatus(message, kind = '') {
  statusBox.className = `status${kind ? ` ${kind}` : ''}`;
  statusBox.textContent = message;
}

async function loadSchedules() {
  const month = Number(monthInput.value), year = Number(yearInput.value);
  if (!Number.isInteger(year) || year < 2020 || year > 2100 || !Number.isInteger(month) || month < 1 || month > 12) {
    setStatus('Informe um mês e um ano válidos (2020 a 2100).', 'error');
    return;
  }

  const button = form.querySelector('button[type="submit"]');
  button.disabled = true;
  setStatus(`Carregando escalas publicadas de ${monthName(month)} de ${year}…`, 'loading');
  results.replaceChildren();
  try {
    const response = await fetch(`/api/public/schedules/${year}/${month}`, { method: 'GET', headers: { Accept: 'application/json' }, credentials: 'omit' });
    const type = response.headers.get('content-type') || '';
    const data = type.includes('json') ? await response.json() : null;
    if (!response.ok) throw new Error(data?.error || `A consulta falhou (${response.status}).`);
    schedulesCache = listOf(data);
    loadedPeriod = { year, month };
    updateDepartmentOptions(schedulesCache);
    renderFilteredSchedules();
  } catch (error) {
    schedulesCache = [];
    loadedPeriod = null;
    results.replaceChildren();
    setStatus(`Não foi possível carregar as escalas: ${error.message}`, 'error');
  } finally { button.disabled = false; }
}

function updateDepartmentOptions(schedules) {
  const selected = departmentInput.value;
  const departments = [...new Set(schedules.map(schedule => String(schedule.departmentName ?? '').trim()).filter(Boolean))]
    .sort((a, b) => a.localeCompare(b, 'pt-BR'));
  departmentInput.replaceChildren(new Option('Todos os setores', ''));
  departments.forEach(name => departmentInput.add(new Option(name, name)));
  if (departments.includes(selected)) departmentInput.value = selected;
}

function renderFilteredSchedules() {
  if (!loadedPeriod) return;
  const { year, month } = loadedPeriod;
  const nameFilter = employeeInput.value.trim().toLocaleLowerCase('pt-BR');
  const departmentFilter = departmentInput.value;
  const dateFilter = dateInput.value;
  const timeFilter = normalizeSearch(timeInput.value);
  const visibleSchedules = schedulesCache.map(schedule => {
    const matchingEmployees = (Array.isArray(schedule.entries) ? schedule.entries : []).filter(entry =>
      String(entry.employeeName ?? '').toLocaleLowerCase('pt-BR').includes(nameFilter) &&
      (!timeFilter || normalizeSearch(entry.startTime && entry.endTime ? `${entry.startTime}-${entry.endTime}` : '').includes(timeFilter)) &&
      (!departmentFilter || schedule.departmentName === departmentFilter));
    return { ...schedule, detailEntries: matchingEmployees, entries: matchingEmployees.filter(entry => !dateFilter || entry.date === dateFilter) };
  }).filter(schedule => schedule.entries.length > 0 || schedule.detailEntries.length > 0);

  results.replaceChildren();
  if (!visibleSchedules.length) {
    const hasFilter = Boolean(nameFilter || departmentFilter || dateFilter || timeFilter);
    const message = hasFilter
      ? `Nenhuma escala publicada corresponde aos filtros em ${monthName(month)} de ${year}.`
      : `Nenhuma escala foi publicada para ${monthName(month)} de ${year}.`;
    results.innerHTML = `<div class="empty"><strong>${esc(hasFilter ? 'Nenhum resultado encontrado' : 'Nenhuma escala publicada')}</strong>${esc(message)}<br>Confira outro período ou fale com a administração da empresa.</div>`;
    setStatus('Consulta concluída. Não há escalas publicadas correspondentes.', 'success');
    return;
  }

  visibleSchedules.forEach(schedule => results.append(renderSchedule(schedule, year, month)));
  const entryCount = visibleSchedules.reduce((total, schedule) => total + schedule.entries.length, 0);
  const viewName = formatInput.value === 'matrix' ? 'matriz' : 'calendário';
  setStatus(`${visibleSchedules.length} escala(s) publicada(s) · ${entryCount} marcação(ões) · visualização em ${viewName}.`, 'success');
}

function renderSchedule(schedule, year, month) {
  const card = document.createElement('article');
  card.className = 'result-card';
  card.setAttribute('aria-label', `Escala publicada de ${schedule.departmentName || 'setor'} para ${monthName(month)} de ${year}`);
  const entries = [...schedule.entries].sort((a, b) => String(a.date).localeCompare(String(b.date)) || String(a.employeeName).localeCompare(String(b.employeeName), 'pt-BR'));
  const byDate = new Map();
  entries.forEach(entry => { byDate.set(entry.date, (byDate.get(entry.date) || 0) + 1); });
  const visibleHolidays = holidaysByDate(entries);
  const primaryView = formatInput.value === 'matrix'
    ? renderMatrix(entries, year, month, visibleHolidays)
    : renderCalendar(entries, byDate, year, month, visibleHolidays);
  const detailEntries = schedule.detailEntries ?? entries;
  const detailHolidays = holidaysByDate(detailEntries);
  const hasPublicOccurrences = detailEntries.some(entry => String(entry.occurrenceNote ?? '').trim());
  const occurrenceLegend = hasPublicOccurrences ? ' · <span class="legend-item"><span class="matrix-occurrence-marker" aria-hidden="true">O</span> Ocorrência autorizada; a descrição pública aparece na data/célula</span>' : '';
  const holidayLegend = detailHolidays.size ? ` · <span class="legend-item">${holidayMarker} Feriado ou ponto facultativo</span>` : '';
  const holidayList = detailHolidays.size
    ? `<ul class="holiday-date-list" aria-label="Feriados e pontos facultativos nas marcações">${[...detailHolidays].sort(([a], [b]) => a.localeCompare(b)).map(([date, descriptions]) => `<li><strong>${esc(formatDate(date))}</strong> · ${esc([...descriptions].join('; '))}</li>`).join('')}</ul>`
    : '';
  const detailTable = `<h3 class="entries-title">Detalhamento por colaborador e dia</h3>${renderMatrix(detailEntries, year, month, detailHolidays)}<p class="legend" aria-label="Legenda da matriz"><strong>Legenda:</strong> <span class="legend-item"><span class="status-dot status-work" aria-hidden="true"></span> Trabalha</span> · <span class="legend-item"><span class="status-dot status-off" aria-hidden="true"></span> Folga ordinária</span> · — = sem marcação${occurrenceLegend}${holidayLegend}.</p>${holidayList}`;
  card.innerHTML = `<header class="result-head"><div><h2>${esc(schedule.departmentName || 'Escala publicada')}</h2><p>${esc(monthName(month))} de ${year}</p></div><span class="badge">Publicado</span></header>${primaryView}${detailTable}`;
  return card;
}

function renderCalendar(entries, byDate, year, month, holidays) {
  const firstDay = new Date(year, month - 1, 1).getDay();
  const dayCount = new Date(year, month, 0).getDate();
  const weekdays = ['Domingo', 'Segunda', 'Terça', 'Quarta', 'Quinta', 'Sexta', 'Sábado'];
  let calendar = weekdays.map((day, index) => `<div class="calendar-cell heading${index === 0 ? ' sunday' : ''}" role="columnheader" aria-label="${esc(`${day}${index === 0 ? ', domingo destacado' : ''}`)}">${esc(day)}</div>`).join('');
  let mobileDays = '';
  calendar += Array.from({ length: firstDay }, () => '<div class="calendar-cell" aria-hidden="true"></div>').join('');
  for (let day = 1; day <= dayCount; day++) {
    const date = `${year}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
    const count = byDate.get(date) || 0;
    const dayEntries = entries.filter(entry => entry.date === date).sort((a, b) => String(a.employeeName).localeCompare(String(b.employeeName), 'pt-BR'));
    const people = dayEntries.map(entry => `${entry.employeeName}: ${entry.status === 'work' ? `Trabalho${entry.startTime && entry.endTime ? ` ${entry.startTime}–${entry.endTime}` : ''}` : 'Folga'}${entry.occurrenceNote ? ` · Ocorrência autorizada: ${entry.occurrenceNote}` : ''}`);
    const isSunday = new Date(year, month - 1, day).getDay() === 0;
    const sundayText = isSunday ? ', domingo destacado' : '';
    const holiday = [...(holidays.get(date) ?? [])].join('; ');
    const holidayBadge = holiday ? `<p class="calendar-holiday">${esc(holiday)}</p>` : '';
    const dayClasses = `${isSunday ? ' sunday' : ''}${holiday ? ' holiday-day' : ''}`;
    const dayLabel = `${day} de ${monthName(month)}${sundayText}${holiday ? `. ${holiday}` : ''}${people.length ? `. ${people.join(' · ')}` : '. Sem marcações'}`;
    const visibleEntries = dayEntries.map(entry => {
      const isWork = entry.status === 'work';
      const detail = isWork
        ? `Trabalho${entry.startTime && entry.endTime ? ` · ${entry.startTime}–${entry.endTime}` : ''}`
        : 'Folga';
      const occurrence = String(entry.occurrenceNote ?? '').trim();
      const abbr = String(entry.occurrenceAbbreviation ?? '').trim();
      const abbrColor = String(entry.occurrenceColor ?? '').trim() || '#64748B';
      const occurrenceBadge = abbr ? `<span class="entry-occurrence-badge" style="background:${esc(abbrColor)}" aria-hidden="true">${esc(abbr)}</span>` : '';
      return `<li class="calendar-entry ${isWork ? 'entry-work' : 'entry-off'}"><span class="entry-employee">${esc(entry.employeeName)}</span><span class="entry-status">${esc(detail)}</span>${occurrenceBadge}${occurrence ? `<span class="entry-occurrence"><strong>Ocorrência autorizada:</strong> ${esc(occurrence)}</span>` : ''}</li>`;
    }).join('');
    calendar += `<div class="calendar-cell${dayClasses}" role="group" aria-label="${esc(dayLabel)}"><span class="number">${String(day).padStart(2, '0')}</span>${holidayBadge}${count ? `<span class="count">${count} marcação(ões)</span>` : ''}${visibleEntries ? `<ul class="calendar-entries" aria-label="Marcações do dia ${day}">${visibleEntries}</ul>` : '<span class="calendar-no-entries">Sem marcações</span>'}</div>`;
    const weekday = weekdays[new Date(year, month - 1, day).getDay()];
    mobileDays += `<article class="calendar-mobile-day${dayClasses}" aria-label="${esc(dayLabel)}"><header><strong>${String(day).padStart(2, '0')} · ${esc(weekday)}</strong><span>${count} marcação(ões)</span></header>${holidayBadge}${visibleEntries ? `<ul class="calendar-entries">${visibleEntries}</ul>` : '<span class="calendar-no-entries">Sem marcações</span>'}</article>`;
  }
  const occurrenceLegend = entries.some(entry => String(entry.occurrenceNote ?? '').trim()) ? '<span class="occurrence-swatch" aria-hidden="true">O</span><span><strong>Ocorrência autorizada</strong> — descrição pública junto à marcação.</span>' : '';
  const holidayLegend = holidays.size ? `<span class="legend-item">${holidayMarker} Feriado ou ponto facultativo</span>` : '';
  return `<div class="calendar-wrap"><div class="calendar" role="group" aria-label="Calendário de escala com total de marcações por dia">${calendar}</div></div><div class="calendar-mobile-list" aria-label="Dias e marcações da escala">${mobileDays}</div><p class="calendar-sunday-legend"><span class="sunday-swatch" aria-hidden="true"></span><strong>Domingo destacado</strong><span>— amarelo identifica domingos.</span>${occurrenceLegend}${holidayLegend}</p>`;
}

function renderMatrix(entries, year, month, holidays) {
  const dayCount = new Date(year, month, 0).getDate();
  const byCell = new Map();
  entries.forEach(entry => {
    const key = `${entry.employeeName}|${entry.date}`;
    byCell.set(key, [...(byCell.get(key) ?? []), entry]);
  });
  const employees = [...new Set(entries.map(entry => String(entry.employeeName ?? '')))]
    .sort((a, b) => a.localeCompare(b, 'pt-BR'));
  const weekdayShort = ['dom', 'seg', 'ter', 'qua', 'qui', 'sex', 'sáb'];
  const headers = Array.from({ length: dayCount }, (_, index) => {
    const day = index + 1;
    const weekdayIndex = new Date(year, month - 1, day).getDay();
    const weekday = weekdayShort[weekdayIndex];
    const dayLabel = String(day).padStart(2, '0');
    const date = `${year}-${String(month).padStart(2, '0')}-${dayLabel}`;
    const holiday = [...(holidays.get(date) ?? [])].join('; ');
    const classes = [weekdayIndex === 0 ? 'matrix-sunday' : '', holiday ? 'matrix-holiday' : ''].filter(Boolean).join(' ');
    const dayDescription = holiday ? `, ${holiday}` : '';
    return `<th scope="col" class="${classes}" title="${esc(`${dayLabel} de ${monthName(month)} (${weekday})${dayDescription}`)}" aria-label="${esc(`Dia ${day}, ${weekday}${dayDescription}`)}"><span>${dayLabel}</span><small class="matrix-weekday">${weekday}</small>${holiday ? holidayMarker : ''}</th>`;
  }).join('');
  const rows = employees.map(employeeName => `<tr><th scope="row" title="${esc(employeeName)}">${esc(employeeName)}</th>${Array.from({ length: dayCount }, (_, index) => {
    const day = index + 1;
    const date = `${year}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
    const cells = byCell.get(`${employeeName}|${date}`) ?? [];
    const states = [...new Set(cells.map(entry => entry.status))];
    const occurrenceNotes = [...new Set(cells.map(entry => String(entry.occurrenceNote ?? '').trim()).filter(Boolean))];
    const occurrenceAbbrs = [...new Map(cells.filter(e => String(e.occurrenceAbbreviation ?? '').trim()).map(e => [String(e.occurrenceAbbreviation).trim(), String(e.occurrenceColor ?? '').trim() || '#64748B'])).entries()];
    const state = states.length === 1 && states[0] === 'work' ? 'work' : states.length === 1 && states[0] === 'off' ? 'off' : states.length === 0 ? 'empty' : 'mixed';
    const stateMarks = states.map(status => `<span class="status-dot ${status === 'work' ? 'status-work' : 'status-off'}" aria-hidden="true"></span>`).join('');
    const occurrenceMark = occurrenceAbbrs.length ? occurrenceAbbrs.map(([a, c]) => `<span class="matrix-occurrence-badge" style="background:${esc(c)}" aria-hidden="true">${esc(a)}</span>`).join('') : (occurrenceNotes.length ? '<span class="matrix-occurrence-marker" aria-hidden="true">O</span>' : '');
    const value = states.length || occurrenceNotes.length
      ? `<span class="matrix-cell-content">${stateMarks}${occurrenceMark}</span>`
      : '<span class="matrix-cell-value matrix-cell-empty" aria-hidden="true">—</span>';
    const hours = cells.filter(entry => entry.status === 'work' && entry.startTime && entry.endTime).map(entry => `${entry.startTime}–${entry.endTime}`);
    const description = states.length ? `${formatDate(date)}: ${states.map(status => status === 'work' ? 'Trabalho' : 'Folga').join('/')} ${hours.join(', ')}`.trim() : '';
    const occurrenceDescription = occurrenceNotes.length ? ` · Ocorrência autorizada: ${occurrenceNotes.join('; ')}` : '';
    const accessibleDescription = `${description || `${formatDate(date)}: Sem registro`}${occurrenceDescription}`;
    const isSunday = new Date(year, month - 1, day).getDay() === 0;
    return `<td class="matrix-${state}${isSunday ? ' matrix-sunday' : ''}" title="${esc(accessibleDescription)}" aria-label="${esc(`${employeeName}, ${accessibleDescription}`)}">${value}</td>`;
  }).join('')}</tr>`).join('');
  return `<div class="matrix-wrap" role="region" aria-label="Matriz de colaboradores por dia" tabindex="0"><table class="matrix-table"><thead><tr><th scope="col">Colaborador</th>${headers}</tr></thead><tbody>${rows}</tbody></table></div>`;
}

form.addEventListener('submit', event => { event.preventDefault(); loadSchedules(); });
employeeInput.addEventListener('input', renderFilteredSchedules);
departmentInput.addEventListener('change', renderFilteredSchedules);
dateInput.addEventListener('change', renderFilteredSchedules);
timeInput.addEventListener('input', renderFilteredSchedules);
formatInput.addEventListener('change', renderFilteredSchedules);
loadSchedules();
