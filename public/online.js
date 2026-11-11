'use strict';

let onlineSeat = null;
let view = null;
let busy = false;
let polling = false;
let requestGeneration = 0;
let connectionLost = false;
const byId = id => document.getElementById(id);
const savedToken = sessionStorage.getItem('fraktura-player');
const playerToken = savedToken || Array.from(crypto.getRandomValues(new Uint8Array(24)), byte => byte.toString(16).padStart(2, '0')).join('');
sessionStorage.setItem('fraktura-player', playerToken);
const params = new URLSearchParams(location.search);
let invite = params.get('room');
byId('playerName').value = localStorage.getItem('fraktura-name') || '';
closeOverlay();

function applyView(next, force = false) {
  const previous = view;
  view = next;
  const inGame = next.status === 'game';
  const waiting = next.status === 'queue' || next.status === 'private';
  byId('lobby').hidden = inGame;
  document.querySelector('main').hidden = !inGame;
  byId('leave').hidden = !inGame;
  byId('playerName').disabled = waiting;
  byId('findMatch').hidden = waiting || !!invite;
  byId('privateMatch').hidden = waiting || !!invite;
  byId('joinMatch').hidden = waiting || !invite;
  byId('cancelWait').hidden = !waiting;
  byId('inviteBox').hidden = next.status !== 'private';
  if (!inGame) {
    byId('backToLobby').hidden = !invite || waiting;
    if (!force && previous?.status === next.status && previous?.room === next.room) return;
    onlineSeat = null;
    byId('battlePanel').classList.add('hidden');
    if (next.status === 'private') {
      const url = new URL(location.pathname, location.origin);
      url.searchParams.set('room', next.room);
      byId('inviteLink').value = url.href;
    }
    byId('lobbyStatus').textContent = next.status === 'queue' ? 'Hledám soupeře, který právě čeká na zápas…'
      : next.status === 'private' ? 'Pošli odkaz soupeři. Zápas začne, až se připojí.'
      : previous?.status === 'game' ? 'Zápas byl ukončen.' : invite ? 'Máš pozvánku do soukromého zápasu.' : '';
    return;
  }
  if (invite) {
    invite = null;
    history.replaceState(null, '', location.pathname);
  }
  if (!force && previous?.room === next.room && previous.version === next.version) return;
  onlineSeat = next.seat;
  state = next.state;
  pendingBattle = next.battle;
  turnPlays = next.plays;
  selectedCard = null;
  selectedUnit = null;
  draggedCard = null;
  touchStart = null;
  unitDrag = null;
  const actionable = state.turn === onlineSeat && !pendingBattle && !state.finished;
  document.querySelector('main .actions').inert = !actionable;
  byId('hand').inert = !actionable;
  render();
  const [first, second] = next.names;
  const activeName = next.names[state.turn];
  const names = `${first} (hráč 1) × ${second} (hráč 2)`;
  byId('onlineStatus').textContent = state.finished ? names : `${names} · ${pendingBattle ? 'Vyhodnocení kola' : actionable ? 'Jsi na tahu' : `Na tahu je ${activeName}`}`;
  if (pendingBattle) showBattle();
  else byId('battlePanel').classList.add('hidden');
  if (state.finished) {
    const totals = state.players.map(player => player.units.reduce((sum, unit) => sum + unit.power, 0));
    const stability = state.players.map(player => player.hp);
    const difference = stability[0] - stability[1] || totals[0] - totals[1];
    msg(difference ? `Vítězí ${next.names[difference > 0 ? 0 : 1]}.` : 'Zápas skončil remízou.');
  } else if (!previous || previous.room !== next.room || previous.state?.turn !== state.turn || previous.battle) {
    msg(actionable ? 'Jsi na tahu. Vylož kartu nebo uprav pořadí svých jednotek.' : 'Čekáš, až soupeř ukončí tah.');
  }
}

async function request(route, body) {
  const response = await fetch('/api/' + route, {
    method: body === undefined ? 'GET' : 'POST',
    headers: { 'x-fraktura-player': playerToken, 'content-type': 'application/json' },
    ...(body === undefined ? {} : { body: JSON.stringify(body) })
  });
  const result = await response.json();
  if (!response.ok) {
    if (result.view) applyView(result.view);
    throw Error(result.error || 'Akci se nepodařilo provést.');
  }
  return result;
}

async function submit(route, body) {
  if (busy) return;
  busy = true;
  requestGeneration++;
  try {
    applyView(await request(route, body));
  } catch (error) {
    if (view?.status === 'game') msg(error.message);
    else byId('lobbyStatus').textContent = error.message;
  } finally {
    busy = false;
  }
}

async function poll() {
  if (busy || polling) return;
  polling = true;
  const generation = requestGeneration;
  try {
    const next = await request('state');
    if (!busy && generation === requestGeneration) {
      const recovered = connectionLost;
      connectionLost = false;
      applyView(next, recovered);
      if (recovered && next.status === 'game' && !next.state.finished) msg('Spojení obnoveno.');
    }
  } catch {
    if (busy || generation !== requestGeneration) return;
    connectionLost = true;
    if (!busy && view?.status !== 'game') byId('lobbyStatus').textContent = 'Spojení se serverem se přerušilo. Obnovuji připojení…';
    if (!busy && view?.status === 'game') msg('Spojení se serverem se přerušilo. Obnovuji připojení…');
  } finally {
    polling = false;
  }
}

function enter(route) {
  const name = byId('playerName').value.trim();
  if (!name) {
    byId('lobbyStatus').textContent = 'Zadej jméno hráče.';
    byId('playerName').focus();
    return;
  }
  localStorage.setItem('fraktura-name', name);
  submit(route, { name, room: invite });
}

byId('findMatch').onclick = () => enter('find');
byId('privateMatch').onclick = () => enter('private');
byId('joinMatch').onclick = () => enter('join');
byId('leave').onclick = () => submit('leave', {});
byId('cancelWait').onclick = () => submit('leave', {});
byId('copyInvite').onclick = async () => {
  const input = byId('inviteLink');
  input.select();
  try {
    if (navigator.clipboard) await navigator.clipboard.writeText(input.value);
    else if (!document.execCommand('copy')) throw Error();
    byId('lobbyStatus').textContent = 'Odkaz zkopírován.';
  } catch {
    byId('lobbyStatus').textContent = 'Odkaz je označený. Zkopíruj ho ručně.';
  }
};

function sendAction(action) {
  if (view?.status === 'game') submit('action', { room: view.room, version: view.version, action });
}

playSelected = function (_replay, drop) {
  if (state.turn !== onlineSeat || state.finished || pendingBattle) return;
  const instance = me().hand[selectedCard];
  if (!instance) return msg('Nejdříve vyber kartu.');
  const c = card(instance.type);
  if (state.energy < c.cost) return msg('Nedostatek energie.');
  if (!isQuickCard(c) && !c.eras.includes(selectedEra)) return msg('Tuto kartu nelze vyložit do zvoleného období.');
  const action = { kind: 'play', id: instance.instanceId, era: selectedEra, unitId: drop?.unitId };
  if (c.id === 'anchor' && !action.unitId) {
    const eligible = me().units.filter(unit => !unit.anchor && !unit.phantom);
    if (!eligible.length) return msg('Nemáš vhodný projev pro ukotvení.');
    action.unitId = choose(eligible, 'Vyber projev k ukotvení')?.id;
    if (!action.unitId) return;
  }
  if (c.paradox) {
    const own = units(onlineSeat, 0).filter(unit => !unit.anchor);
    const enemy = units(other(onlineSeat), 0).filter(unit => !unit.anchor && unit.power <= 4);
    if (!own.length || !enemy.length) return msg('Paradox vyžaduje vlastní oběť i platný nepřátelský cíl v Minulosti.');
    action.sacrifice = choose(own, 'Vyber vlastní jednotku k obětování v Minulosti')?.id;
    if (!action.sacrifice) return;
    action.target = choose(enemy, 'Vyber nepřátelský cíl v Minulosti')?.id;
    if (!action.target) return;
  }
  sendAction(action);
};
endTurn = () => sendAction({ kind: 'end' });
continueAfterBattle = () => sendAction({ kind: 'continue' });
returnPlayedCard = id => sendAction({ kind: 'return', id });
moveUnitToEra = (id, era) => sendAction({ kind: 'move', id, era });
reorderUnit = (id, target) => sendAction({ kind: 'reorder', id, target });

applyView({ status: 'lobby' });
setInterval(poll, 950);
poll();
