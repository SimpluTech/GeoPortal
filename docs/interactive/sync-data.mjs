import assert from 'node:assert/strict';
import { readFileSync, writeFileSync, statSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const directory = dirname(fileURLToPath(import.meta.url));
const root = resolve(directory, '../..');
const read = file => readFileSync(resolve(root, file), 'utf8');
const data = JSON.parse(readFileSync(resolve(directory, 'architecture.json'), 'utf8'));

function indexed(items, name, required) {
  assert(Array.isArray(items) && items.length, name + ' must have records');
  const result = new Map();
  for (const item of items) {
    assert.match(item.id, /^[a-z0-9.-]+$/i, name + ' ID');
    assert(!result.has(item.id), 'Duplicate ' + name + ' ID: ' + item.id);
    for (const field of ['title', ...required]) assert(item[field] !== undefined, item.id + ' missing ' + field);
    result.set(item.id, item);
  }
  return result;
}

const components = indexed(data.components, 'component', ['purpose', 'sources']);
const diagrams = indexed(data.diagrams, 'diagram', ['nodes', 'edges', 'kind', 'description']);
const decisions = indexed(data.decisions, 'decision', ['decision', 'context', 'consequences', 'components', 'sources']);
const entities = indexed(data.database.entities, 'entity', ['columns', 'sources']);
indexed(data.flows, 'flow', ['status', 'steps']);
indexed(data.endpoints, 'endpoint', ['method', 'route', 'request', 'response', 'exampleRequest', 'exampleResponse']);
indexed(data.milestones, 'milestone', ['status', 'objective', 'completed', 'remaining', 'decisions', 'acceptance', 'evidence']);
indexed(data.learning, 'lesson', ['reference', 'decision', 'exercise', 'test']);
indexed(data.debugging, 'debugging entry', ['sources', 'detail']);

let pathCount = 0;
function checkPath(path) {
  assert(typeof path === 'string' && !path.startsWith('/') && !path.split('/').includes('..'), 'Invalid path: ' + path);
  assert(statSync(resolve(root, path)).isFile(), 'Expected file: ' + path);
  pathCount++;
}
function optionalPath(value) {
  if (/\.[a-z]+$/i.test(value) && !value.includes(' ')) checkPath(value);
}
function visit(value) {
  if (!value || typeof value !== 'object') return;
  for (const [key, entry] of Object.entries(value)) {
    if (key === 'sources' || key === 'references') entry.forEach(checkPath);
    else if (key === 'reference') checkPath(entry);
    else if (key === 'tests' || key === 'test') optionalPath(entry);
    else visit(entry);
  }
}
visit(data);

function graph(nodes, edges, known) {
  const ids = new Set(nodes);
  assert.equal(ids.size, nodes.length, 'Duplicate graph node');
  nodes.forEach(id => assert(known.has(id), 'Unknown graph node: ' + id));
  assert.equal(new Set(edges.map(edge => edge.join('>'))).size, edges.length, 'Duplicate graph edge');
  for (const edge of edges) {
    assert(edge.length === 2 && edge.every(id => ids.has(id)), 'Invalid edge: ' + edge);
  }
  const remaining = new Set(ids);
  while (remaining.size) {
    const roots = [...remaining].filter(id => !edges.some(([from, to]) => to === id && remaining.has(from)));
    assert(roots.length, 'Cycle in diagram');
    roots.forEach(id => remaining.delete(id));
  }
}
for (const value of diagrams.values()) graph(value.nodes, value.edges, components);
for (const component of components.values()) {
  assert(data.diagrams.some(value => value.nodes.includes(component.id)), 'Unlinked component: ' + component.id);
  if (!component.dependencies) continue;
  const project = component.sources.find(file => file.endsWith('.csproj'));
  const actual = [...read(project).matchAll(/<ProjectReference\s+Include="([^"]+)"/g)]
    .map(([, name]) => resolve(root, dirname(project), name.replaceAll('\\', '/')));
  const expected = component.dependencies.map(id => resolve(root, components.get(id).sources[0]));
  assert.deepEqual(actual.sort(), expected.sort(), project + ' dependency list');
  assert.deepEqual(diagrams.get('solution').edges.filter(([from]) => from === component.id)
    .map(([, target]) => target).sort(), [...component.dependencies].sort(), project + ' solution edges');
}
for (const decision of decisions.values()) {
  decision.components.forEach(id => assert(components.has(id), 'Unknown ADR component: ' + id));
  const source = read(decision.sources[0]).replaceAll('\r\n', '\n');
  for (const [name, key] of [['Context', 'context'], ['Decision', 'decision'], ['Consequences', 'consequences']]) {
    const excerpt = source.split('## ' + name + '\n')[1].split('\n## ')[0].trim();
    assert.equal(decision[key], excerpt, decision.id + ' ' + name + ' differs from source');
  }
}
for (const item of data.milestones) item.decisions.forEach(id => assert(decisions.has(id), 'Unknown milestone ADR: ' + id));
for (const item of data.learning) assert(decisions.has(item.decision), 'Unknown lesson ADR: ' + item.decision);
for (const flow of data.flows) {
  assert(flow.steps.length, 'Empty flow: ' + flow.id);
  for (const step of flow.steps) {
    assert(components.has(step.component), 'Unknown flow component: ' + step.component);
    for (const field of ['title', 'symbol', 'input', 'output', 'validation', 'database', 'errors', 'reference', 'tests']) {
      assert.equal(typeof step[field], 'string', flow.id + ' missing ' + field);
    }
  }
}
graph([...entities.keys()], data.database.relationships.map(item => [item.parent, item.child]), entities);
for (const relation of data.database.relationships) {
  assert(entities.get(relation.child).columns.some(column => column.name === relation.foreignKey && column.key === 'FK'),
    'Unknown foreign key: ' + relation.foreignKey);
}

const target = resolve(directory, 'architecture.data.js');
const generated = '// Generated from architecture.json by sync-data.mjs.\nwindow.geoPortalKnowledge = ' +
  JSON.stringify(data, null, 2) + ';\n';
const mode = process.argv[2] ?? '--check';
assert(['--check', '--write'].includes(mode), 'Use --check or --write');
if (mode === '--write') writeFileSync(target, generated, 'utf8');
assert.equal(readFileSync(target, 'utf8'), generated, 'Generated data differs. Run sync-data.mjs --write');
console.log('Validated JSON, generated data, project references, graphs, ADR excerpts and ' + pathCount + ' file references.');
