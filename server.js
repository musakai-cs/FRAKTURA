'use strict';

const http = require('node:http');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const { randomBytes } = require('node:crypto');

const publicDir = path.join(__dirname, 'public');
const engineSource = fs.readFileSync(path.join(publicDir, 'game.js'), 'utf8');
const engine = new vm.Script(engineSource + `
  ({
    snapshot(seat) {
      const visible = structuredClone(state);
      visible.players.forEach((player,index)=>{
        player.deckCount=player.deck.length;
        player.handCount=player.hand.length;
        delete player.deck;
        if(index!==seat)delete player.hand;
      });
      return {state:visible,battle:pendingBattle,plays:seat===state.turn?turnPlays:[]};
    },
    apply(seat,action) {
      if(state.finished)return 'Zápas už skončil.';
      if(action.kind==='continue'&&pendingBattle){
        continueAfterBattle();
        return null;
      }
      if(seat!==state.turn||pendingBattle)return 'Teď nemůžeš provést tuto akci.';
      if(action.kind==='end'){endTurn();return null;}
      if(action.kind==='play'){
        if(!Number.isInteger(action.era)||!ERAS[action.era])return 'Neplatné období.';
        selectedCard=me().hand.findIndex(instance=>instance.instanceId===action.id);
        if(selectedCard<0)return 'Karta už není v ruce.';
        selectedEra=action.era;
        const c=card(me().hand[selectedCard].type);
        if(c.paradox&&(!action.sacrifice||!action.target))return 'Vyber vlastní oběť a nepřátelský cíl.';
        return playSelected(null,{unitId:action.unitId,sacrifice:action.sacrifice,target:action.target})===true?null:getMessage();
      }
      const source=me().units.find(u=>u.id===action.id);
      if(action.kind==='return'){
        if(!turnPlays.some(play=>play.id===action.id))return 'Tuto kartu nelze vrátit.';
        returnPlayedCard(action.id);
      }else if(action.kind==='move'){
        if(!canMoveUnit(source,action.era))return 'Jednotku do tohoto období nelze přesunout.';
        const before=state;
        moveUnitToEra(action.id,action.era);
        if(state===before)return getMessage();
      }else if(action.kind==='reorder'){
        const target=me().units.find(u=>u.id===action.target);
        if(!source||!target||source===target||source.era!==target.era)return 'Neplatné pořadí.';
        reorderUnit(source.id,target.id);
      }else return 'Neznámá akce.';
      return null;
    }
  })
`);

function newEngine() {
  const nodes = new Map();
  const document = {
    getElementById(id) {
      if (!nodes.has(id)) nodes.set(id, { classList: { add() {}, remove() {} } });
      return nodes.get(id);
    }
  };
  return engine.runInNewContext({
    document,
    structuredClone,
    getMessage: () => document.getElementById('message').textContent || 'Akci nelze provést.'
  });
}

const rooms = new Map();
const queue = new Map();
const roomByToken = new Map();
const WAIT_TTL = 30_000;
const ROOM_TTL = 6 * 60 * 60_000;
const tokenPattern = /^[a-f0-9]{48}$/;

function newRoom(first, second) {
  const id = randomBytes(12).toString('hex');
  const players = second ? [first, second] : [first];
  const room = { id, players, version: 0, touched: Date.now(), game: second ? newEngine() : null };
  rooms.set(id, room);
  for (const player of players) {
    queue.delete(player.token);
    roomByToken.set(player.token, room);
  }
  return room;
}

function cleanup() {
  const now = Date.now();
  for (const [token, player] of queue) if (now - player.touched > WAIT_TTL) queue.delete(token);
  for (const [id, room] of rooms) {
    if (now - room.touched <= ROOM_TTL) continue;
    rooms.delete(id);
    for (const player of room.players) roomByToken.delete(player.token);
  }
}

function lobbyView(token) {
  const room = roomByToken.get(token);
  if (!room) return { status: queue.has(token) ? 'queue' : 'lobby' };
  const seat = room.players.findIndex(player => player.token === token);
  return {
    status: room.game ? 'game' : 'private',
    room: room.id,
    seat,
    names: room.players.map(player => player.name),
    version: room.version,
    ...(room.game?.snapshot(seat) ?? {})
  };
}

function send(response, status, body) {
  response.writeHead(status, { 'content-type': 'application/json; charset=utf-8', 'cache-control': 'no-store' });
  response.end(JSON.stringify(body));
}

async function readBody(request) {
  let raw = '';
  for await (const chunk of request) {
    raw += chunk;
    if (raw.length > 8192) throw Error('Tělo požadavku je příliš velké.');
  }
  return JSON.parse(raw || '{}');
}

async function api(request, response, route) {
  const token = request.headers['x-fraktura-player'];
  if (typeof token !== 'string' || !tokenPattern.test(token)) return send(response, 401, { error: 'Chybí identifikace hráče.' });
  cleanup();
  const room = roomByToken.get(token);
  if (room) room.touched = Date.now();
  if (request.method === 'GET' && route === '/api/state') {
    if (queue.has(token)) queue.get(token).touched = Date.now();
    return send(response, 200, lobbyView(token));
  }
  if (request.method !== 'POST') return send(response, 405, { error: 'Nepovolená metoda.' });
  const body = await readBody(request);
  const current = roomByToken.get(token);
  const fail = (error, status = 400) => send(response, status, { error, view: lobbyView(token) });
  if (!body || typeof body !== 'object') return fail('Neplatný požadavek.');
  if (route === '/api/leave') {
    queue.delete(token);
    if (current) {
      rooms.delete(current.id);
      for (const player of current.players) roomByToken.delete(player.token);
    }
  } else if (route === '/api/action') {
    if (!current?.game || body.room !== current.id) return fail('Zápas už není dostupný.', 404);
    if (body.version !== current.version) return fail('Stav zápasu se změnil. Zkus akci znovu.', 409);
    const action = body.action;
    if (!action || typeof action.kind !== 'string') return fail('Chybí akce.');
    const seat = current.players.findIndex(player => player.token === token);
    const error = current.game.apply(seat, action);
    if (error) return fail(error);
    current.version++;
  } else if (['/api/find', '/api/private', '/api/join'].includes(route)) {
    if (current) {
      if (route === '/api/join' && current.id !== body.room) return fail('Nejdřív opusť aktuální zápas.');
      return send(response, 200, lobbyView(token));
    }
    const name = typeof body.name === 'string' ? body.name.trim() : '';
    if (!name || name.length > 24) return fail('Zadej jméno o délce 1 až 24 znaků.');
    const player = { token, name, touched: Date.now() };
    if (route === '/api/find') {
      const opponent = [...queue.values()].find(candidate => candidate.token !== token);
      if (opponent) newRoom(opponent, player);
      else queue.set(token, player);
    } else if (route === '/api/private') {
      newRoom(player);
    } else {
      const invited = rooms.get(body.room);
      if (!invited || invited.game) return fail('Pozvánka není dostupná nebo je zápas už obsazený.', 404);
      invited.game = newEngine();
      invited.players.push(player);
      invited.touched = Date.now();
      queue.delete(token);
      roomByToken.set(token, invited);
    }
  } else {
    return fail('Neznámá cesta.', 404);
  }
  send(response, 200, lobbyView(token));
}

const contentTypes = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.webp': 'image/webp' };

const server = http.createServer(async (request, response) => {
  try {
    const { pathname } = new URL(request.url, 'http://localhost');
    if (pathname.startsWith('/api/')) return await api(request, response, pathname);
    const file = pathname === '/' ? '/index.html' : pathname;
    if (!/^\/(index\.html|game\.js|online\.js|art\/[a-z]+\.webp)$/.test(file)) return send(response, 404, { error: 'Soubor nenalezen.' });
    const bytes = fs.readFileSync(path.join(publicDir, file.slice(1)));
    response.writeHead(200, { 'content-type': contentTypes[path.extname(file)], 'x-content-type-options': 'nosniff' });
    response.end(bytes);
  } catch (error) {
    if (error instanceof SyntaxError || error.code === 'ENOENT') return send(response, 400, { error: 'Neplatný požadavek.' });
    console.error(error);
    send(response, 500, { error: 'Požadavek se nepodařilo zpracovat.' });
  }
});

if (require.main === module) {
  const port = Number(process.env.PORT || 8080);
  server.listen(port, '0.0.0.0', () => console.log(`FRAKTURA běží na http://localhost:${server.address().port}`));
}
module.exports = server;
