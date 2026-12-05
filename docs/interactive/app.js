'use strict';

const data = window.geoPortalKnowledge;
const pages = {
  overview: 'Overview', architecture: 'Architecture', flows: 'Execution flows',
  api: 'API explorer', database: 'Database', roadmap: 'Roadmap',
  decisions: 'Decisions', verification: 'Testing and CI', learning: 'Learning centre',
  debugging: 'Debugging'
};
const main = document.querySelector('main');
const navigation = document.querySelector('nav');
const query = document.querySelector('#query');
const components = new Map(data.components.map(item => [item.id, item]));
const svgNamespace = 'http://www.w3.org/2000/svg';

function element(tag, value, className) {
  const node = document.createElement(tag);
  if (value !== undefined) node.textContent = value;
  if (className) node.className = className;
  return node;
}

function link(label, href) {
  const anchor = element('a', label);
  anchor.href = href;
  return anchor;
}

function localLink(path) {
  return link(path, '../../' + path);
}

function route(page, id) {
  return '#' + page + (id ? '/' + encodeURIComponent(id) : '');
}

function list(items, render = item => item, ordered = false) {
  const result = element(ordered ? 'ol' : 'ul');
  for (const item of items) {
    const row = element('li');
    row.append(render(item));
    result.append(row);
  }
  return result;
}

function fields(pairs) {
  const table = element('dl');
  for (const [label, value] of pairs) {
    if (value === undefined || value === '') continue;
    const detail = element('dd');
    detail.append(value);
    table.append(element('dt', label), detail);
  }
  return table;
}

function paragraph(value) {
  return element('p', value);
}

function sourceList(paths) {
  return list(paths, localLink);
}

function sourceOrText(value) {
  return /\.[a-z]+$/i.test(value) && !value.includes(' ') ? localLink(value) : value;
}

function disclosure(label, ...children) {
  const panel = element('details');
  panel.append(element('summary', label), ...children);
  return panel;
}

function badge(value) {
  return element('span', value, 'badge' + (/progress|planned|deferred/i.test(value) ? ' pending' : ''));
}

function heading(title, description) {
  main.append(element('h1', title));
  if (description) main.append(paragraph(description));
}

function overview() {
  const meta = data.meta;
  const hero = element('section', undefined, 'hero');
  hero.append(element('h1', 'GeoPortal knowledge base'),
    paragraph('Architecture, release evidence and developer walkthroughs for the GeoPortal foundation.'),
    link(meta.release + ' release', meta.releaseUrl), ' · ', link('Hosted master CI', meta.ci),
    ' · ', link('Repository', meta.repository));
  const metrics = element('section', undefined, 'metrics');
  for (const [value, label] of [[meta.release, 'Latest release'], [meta.current, 'Current development'],
    [meta.unit, 'Unit tests passed'], [meta.integration, 'Integration tests passed'],
    [data.decisions.length, 'Accepted decisions']]) {
    const metric = element('div', undefined, 'metric');
    metric.append(element('strong', value), element('span', label));
    metrics.append(metric);
  }
  const panels = element('div', undefined, 'grid');
  const evidence = element('section', undefined, 'panel');
  evidence.append(element('h2', 'Verified baseline'), paragraph(meta.build),
    paragraph('Zero test failures or skips. Released commit ' + meta.commit + '.'),
    paragraph('Knowledge base updated ' + meta.updated + '.'));
  const milestones = element('section', undefined, 'panel');
  const completed = data.milestones.filter(item => item.status === 'Completed');
  milestones.append(element('h2', 'Milestone status'), paragraph(completed.length +
    ' completed records across release and milestone entries.'),
    list(data.milestones.filter(item => ['v0.3.1', 'm1.1', 'm1.2', 'v0.4'].includes(item.id)),
      item => link(item.title + ' · ' + item.status, route('roadmap', item.id))),
    link('All completed and pending milestones', route('roadmap')));
  panels.append(evidence, milestones);
  main.append(hero, metrics, panels, disclosure('Outstanding technical limitations', list(meta.limitations)),
    disclosure('Project documentation', sourceList(data.references)));
}

function svg(tag, attributes = {}, value) {
  const node = document.createElementNS(svgNamespace, tag);
  for (const [key, attribute] of Object.entries(attributes)) node.setAttribute(key, attribute);
  if (value !== undefined) node.textContent = value;
  return node;
}

function diagram(nodes, edges, title, selectedId, onSelect) {
  const width = 184;
  const height = 44;
  const layerWidth = 220;
  const depth = new Map();
  // Layout by dependency depth. Arrow directions follow the supplied edges.
  function layer(id) {
    if (!depth.has(id)) {
      const parents = edges.filter(([, to]) => to === id).map(([from]) => layer(from) + 1);
      depth.set(id, Math.max(0, ...parents));
    }
    return depth.get(id);
  }
  const columns = [];
  for (const item of nodes) (columns[layer(item.id)] ??= []).push(item);
  const diagramHeight = Math.max(...columns.map(col => col.length)) * 76 + 16;
  const diagramWidth = columns.length * layerWidth + 8;
  const positions = new Map();
  columns.forEach((col, x) => col.forEach((item, y) => positions.set(item.id, [
    22 + x * layerWidth, (diagramHeight - col.length * 76) / 2 + 16 + y * 76
  ])));

  const graphic = svg('svg', { viewBox: '0 0 ' + diagramWidth + ' ' + diagramHeight,
    role: 'group', 'aria-label': title });
  graphic.style.setProperty('--diagram-width', Math.min(diagramWidth, columns.length * 202) + 'px');
  const marker = svg('marker', { id: 'arrow', viewBox: '0 0 10 10', refX: 9, refY: 5,
    markerWidth: 7, markerHeight: 7, orient: 'auto-start-reverse' });
  marker.append(svg('path', { d: 'M0 0 L10 5 L0 10 Z' }));
  const defs = svg('defs');
  defs.append(marker);
  graphic.append(defs);

  for (const [from, to] of edges) {
    const [x, y] = positions.get(from);
    const [tx, ty] = positions.get(to);
    const sx = x + width;
    const sy = y + height / 2;
    const ey = ty + height / 2;
    const mid = (sx + tx) / 2;
    const edge = svg('path', { class: 'edge', d: 'M ' + sx + ' ' + sy + ' C ' +
      mid + ' ' + sy + ', ' + mid + ' ' + ey + ', ' + tx + ' ' + ey, 'marker-end': 'url(#arrow)' });
    edge.append(svg('title', {}, from + ' → ' + to));
    graphic.append(edge);
  }

  const buttons = [];
  for (const item of nodes) {
    const [x, y] = positions.get(item.id);
    const node = svg('g', { transform: 'translate(' + x + ' ' + y + ')', role: 'button', tabindex: 0,
      'aria-label': item.title, 'aria-pressed': item.id === selectedId });
    node.append(svg('rect', { width, height, rx: 8 }),
      svg('text', { x: width / 2, y: 27, 'text-anchor': 'middle' }, item.title));
    function select() {
      for (const button of buttons) button.setAttribute('aria-pressed', String(button === node));
      onSelect(item);
    }
    node.addEventListener('click', select);
    node.addEventListener('keydown', event => {
      if (event.key === 'Enter' || event.key === ' ') {
        event.preventDefault();
        select();
      }
    });
    buttons.push(node);
    graphic.append(node);
  }
  const wrapper = element('div', undefined, 'svg-wrap');
  wrapper.tabIndex = 0;
  wrapper.setAttribute('role', 'group');
  wrapper.setAttribute('aria-label', title + ' diagram viewport');
  wrapper.append(graphic);
  return wrapper;
}

function picker(items, current, label, onChange) {
  const field = element('label', label + ' ');
  const select = element('select');
  for (const item of items) {
    const option = element('option', item.title);
    option.value = item.id;
    select.append(option);
  }
  select.value = current.id;
  select.addEventListener('change', () => onChange(items.find(item => item.id === select.value)));
  field.append(select);
  return field;
}

function architecture(id) {
  heading('Architecture', 'Choose a diagram, then select a node to inspect it. Scroll wider diagrams horizontally.');
  const current = data.diagrams.find(item => item.id === id || item.id === id?.split('~')[0]) ?? data.diagrams[0];
  const selected = current.nodes.includes(id?.split('~')[1]) ? id.split('~')[1] : current.nodes[0];
  const controls = element('div', undefined, 'controls');
  controls.append(picker(data.diagrams, current, 'Diagram', item => go('architecture', item.id)), badge(current.kind));
  const split = element('div', undefined, 'split');
  const detail = element('section', undefined, 'panel');
  detail.setAttribute('aria-live', 'polite');
  function show(item) {
    const deps = item.dependencies;
    detail.replaceChildren(element('h2', item.title), paragraph(item.purpose), fields([
      ['Direct project references', deps && (deps.map(key => components.get(key).title).join(', ') || 'None')],
      ['Classes and interfaces', item.classes], ['Dependency injection', item.di],
      ['Implemented', item.implemented], ['Limitations', item.limitations], ['Planned', item.planned]
    ]), sourceList(item.sources));
  }
  show(components.get(selected));
  split.append(diagram(current.nodes.map(key => components.get(key)), current.edges, current.title, selected, show), detail);
  main.append(controls, paragraph(current.description), split, disclosure('Connections',
    list(current.edges, ([from, to]) => components.get(from).title + ' → ' + components.get(to).title)));
}

function flows(id) {
  heading('Execution flows', 'Choose a flow and select a step to inspect its source and behaviour.');
  const flow = data.flows.find(item => item.id === id) ?? data.flows[0];
  const controls = element('div', undefined, 'controls');
  controls.append(picker(data.flows, flow, 'Flow', item => go('flows', item.id)), badge(flow.status));
  const choices = element('div', undefined, 'choices');
  const detail = element('section', undefined, 'panel');
  detail.setAttribute('aria-live', 'polite');
  function show(step, index) {
    Array.from(choices.children).forEach((button, i) => button.setAttribute('aria-pressed', String(i === index)));
    detail.replaceChildren(element('h2', step.title), fields([
      ['Responsible component', components.get(step.component).title], ['Class or method', step.symbol],
      ['Input', step.input], ['Output', step.output], ['Validation', step.validation],
      ['Database interaction', step.database], ['Error handling', step.errors],
      ['Source', localLink(step.reference)], ['Related tests', sourceOrText(step.tests)]
    ]));
  }
  flow.steps.forEach((step, index) => {
    const button = element('button', (index + 1) + '. ' + step.title);
    button.addEventListener('click', () => show(step, index));
    choices.append(button);
  });
  show(flow.steps[0], 0);
  main.append(controls, choices, detail);
}

function api(id) {
  heading('API explorer', 'Examples use synthetic data. This explorer does not send HTTP requests. General request limits may also return 413.');
  for (const item of data.endpoints) {
    const panel = disclosure(item.title, paragraph(item.purpose), fields([
      ['Request', item.request], ['Response', item.response], ['Validation', item.validation],
      ['HTTP status codes', item.status], ['Controller', item.controller], ['Service', item.service],
      ['Entities', item.entities], ['Related tests', sourceOrText(item.tests)]
    ]), sourceList(item.sources), element('h3', 'Example request'), element('pre', item.exampleRequest),
    element('h3', 'Example response body'), element('pre', JSON.stringify(item.exampleResponse, null, 2)));
    panel.open = id === item.id;
    if (panel.open) panel.dataset.target = 'true';
    main.append(panel);
  }
}

function database(id) {
  const db = data.database;
  heading('Database explorer', db.description);
  const entity = db.entities.find(item => item.id === id) ?? db.entities[0];
  const detail = element('section', undefined, 'panel');
  detail.setAttribute('aria-live', 'polite');
  function show(item) {
    const wrapper = element('div', undefined, 'table-wrap');
    const table = element('table');
    const header = table.createTHead().insertRow();
    for (const name of ['Property', 'CLR type', 'PostgreSQL', 'Nullable', 'Key']) {
      const cell = element('th', name);
      cell.scope = 'col';
      header.append(cell);
    }
    const body = table.createTBody();
    for (const column of item.columns) {
      const row = body.insertRow();
      for (const field of [column.name, column.type, column.sql, column.nullable ? 'Yes' : 'No', column.key]) {
        row.insertCell().textContent = field;
      }
    }
    wrapper.append(table);
    detail.replaceChildren(element('h2', item.title), wrapper, sourceList(item.sources));
  }
  show(entity);
  const edges = db.relationships.map(item => [item.parent, item.child]);
  const split = element('div', undefined, 'split');
  split.append(diagram(db.entities, edges, 'Entity relationships', entity.id, show), detail);
  main.append(split, disclosure('Foreign keys and cardinality', list(db.relationships, item =>
    db.entities.find(entity => entity.id === item.parent).title + ' → ' +
    db.entities.find(entity => entity.id === item.child).title + ' (' + item.foreignKey + '). ' +
    item.cardinality + '. On delete: ' + item.delete + '.')),
  disclosure('Status enumerations', fields(Object.entries(db.enums).map(([key, value]) =>
    [key, Object.entries(value).map(([name, number]) => name + ' = ' + number).join(', ')]))),
  disclosure('Schema and migration sources', sourceList(db.sources)));
}

function roadmap(id) {
  heading('Roadmap and development history', 'Future scope remains subject to approval. Progress counts completed records in this inventory.');
  const completed = data.milestones.filter(item => item.status === 'Completed').length;
  const progress = element('progress', undefined, 'progress');
  progress.max = data.milestones.length;
  progress.value = completed;
  progress.setAttribute('aria-label', 'Completed release and milestone records');
  main.append(progress, paragraph(completed + ' of ' + data.milestones.length + ' records are completed.'));
  for (const item of data.milestones) {
    const panel = disclosure(item.id.toUpperCase() + ' · ' + item.title,
      badge(item.status), fields([
        ['Objective', item.objective], ['Completed', item.completed], ['Remaining', item.remaining],
        ['Acceptance criteria', item.acceptance], ['Verification', item.evidence],
        ['Decisions', item.decisions.length ? list(item.decisions, decision => link(decision, route('decisions', decision))) : 'None recorded'],
        ['Commit', item.commit], ['Tag', item.tag],
        ['PR', item.pr && link('Pull request', item.pr)], ['Release', item.release && link('GitHub release', item.release)]
      ]), sourceList(item.sources));
    panel.open = id === item.id;
    if (panel.open) panel.dataset.target = 'true';
    main.append(panel);
  }
}

function decisions(id) {
  heading('Architecture decisions', 'Accepted context, decision and consequences from the authoritative ADR files.');
  for (const item of data.decisions) {
    const panel = disclosure(item.id + ' · ' + item.title, badge(item.status),
      fields([['Context', item.context], ['Decision', item.decision], ['Consequences', item.consequences],
        ['Related components', list(item.components, key => {
          const target = data.diagrams.find(diagram => diagram.nodes.includes(key));
          return link(components.get(key).title, route('architecture', target.id + '~' + key));
        })]]), sourceList(item.sources));
    panel.open = id === item.id;
    if (panel.open) panel.dataset.target = 'true';
    main.append(panel);
  }
}

function verification() {
  heading('Testing and CI', data.verification.description);
  for (const [title, description] of data.verification.topics) main.append(disclosure(title, paragraph(description)));
  main.append(disclosure('Verification commands', element('pre', data.verification.commands)),
    disclosure('Runbooks and source files', sourceList(data.verification.sources)));
}

function learning(id) {
  heading('Learning centre', 'Read the concept, find where GeoPortal uses it and try the exercise. Snippets illustrate the concept.');
  for (const item of data.learning) {
    const panel = disclosure(item.title, fields([['Concept', item.explanation], ['In GeoPortal', item.use],
      ['Source', localLink(item.reference)], ['Decision', link(item.decision, route('decisions', item.decision))],
      ['Related test or verification', sourceOrText(item.test)], ['Exercise', item.exercise]]));
    if (item.example) panel.append(element('pre', item.example));
    panel.open = id === item.id;
    if (panel.open) panel.dataset.target = 'true';
    main.append(panel);
  }
}

function debugging(id) {
  heading('Debugging guide', 'Suggested breakpoints for a future walkthrough with synthetic data and isolated resources.');
  for (const item of data.debugging) {
    const panel = disclosure(item.title, badge(item.status), paragraph(item.detail), sourceList(item.sources));
    panel.open = item.id === id;
    if (panel.open) panel.dataset.target = 'true';
    main.append(panel);
  }
}

function search(value) {
  query.value = value ?? '';
  heading('Search results');
  const terms = query.value.trim().toLowerCase().split(/\s+/).filter(Boolean);
  const index = [
    ['architecture', data.diagrams], ['architecture', data.components.map(item => ({
      ...item, id: data.diagrams.find(diagram => diagram.nodes.includes(item.id)).id + '~' + item.id
    }))], ['flows', data.flows], ['api', data.endpoints], ['database', data.database.entities],
    ['roadmap', data.milestones], ['decisions', data.decisions], ['learning', data.learning],
    ['debugging', data.debugging], ['verification', [data.verification]], ['overview', [{ title: 'Overview', ...data.meta }]]
  ];
  const results = index.flatMap(([page, items]) => items.filter(item =>
    terms.length && terms.every(term => JSON.stringify(item).toLowerCase().includes(term)))
    .map(item => ({ page, item })));
  main.append(paragraph(terms.length ? results.length + ' results for “' + query.value + '”.' : 'Enter a search term.'));
  if (results.length) main.append(list(results, ({ page, item }) =>
    link(item.title + ' · ' + pages[page], route(page, item.id))));
}

const views = { overview, architecture, flows, api, database, roadmap, decisions, verification, learning, debugging, search };
const navigationLinks = Object.entries(pages).map(([key, title]) => {
  const anchor = link(title, route(key));
  navigation.append(anchor);
  return [key, anchor];
});

function go(page, id) {
  const target = route(page, id);
  if (location.hash === target) render(true);
  else location.hash = target;
}

function render(focus) {
  const [key, encoded] = location.hash.slice(1).split('/');
  if (key === 'content' && main.childElementCount) return;
  const page = Object.hasOwn(views, key) ? key : 'overview';
  let id;
  try { id = encoded && decodeURIComponent(encoded); } catch { id = undefined; }
  for (const [name, anchor] of navigationLinks) {
    if (page === name) anchor.setAttribute('aria-current', 'page');
    else anchor.removeAttribute('aria-current');
  }
  main.replaceChildren();
  views[page](id);
  const target = main.querySelector('[data-target]');
  if (target) {
    target.querySelector('summary').focus();
    target.scrollIntoView({ block: 'nearest' });
  } else if (focus) {
    main.focus();
    window.scrollTo(0, 0);
  }
}

document.querySelector('#search').addEventListener('submit', event => {
  event.preventDefault();
  if (query.value.trim()) go('search', query.value.trim());
});

const theme = document.querySelector('#theme');
try {
  const saved = localStorage.getItem('geoportal-knowledge-theme');
  if (['auto', 'light', 'dark'].includes(saved)) theme.value = saved;
} catch { /* Some file origins disallow storage. */ }

function applyTheme() {
  if (theme.value === 'auto') delete document.documentElement.dataset.theme;
  else document.documentElement.dataset.theme = theme.value;
}
theme.addEventListener('change', () => {
  applyTheme();
  try { localStorage.setItem('geoportal-knowledge-theme', theme.value); } catch { /* Session-only theme. */ }
});
window.addEventListener('hashchange', () => render(true));
applyTheme();
render(false);
