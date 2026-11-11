
let draggedCard=null,touchStart=null;
const ERAS=['Minulost','Přítomnost','Budoucnost'];
const CARDS=[
{id:'guardian',name:'Prastarý strážce',cost:2,power:2,hp:4,eras:[0],desc:'Budoucnost: získá štít +2 životy.'},
{id:'mage',name:'Chronomág',cost:3,power:2,hp:3,eras:[0,1],desc:'Při příchodu do Budoucnosti: +1 energie.'},
{id:'scout',name:'Časový průzkumník',cost:1,power:1,hp:2,eras:[0,1],desc:'Budoucnost: +2 síla.'},
{id:'hunter',name:'Lovec okamžiků',cost:3,power:3,hp:3,eras:[1,2],desc:'Budoucnost: +1 síla.'},
{id:'titan',name:'Budoucí titán',cost:5,power:5,hp:6,eras:[2],desc:'Silný okamžitý nástup. Nešíří se.'},
{id:'archivist',name:'Archivář ozvěn',cost:2,power:2,hp:3,eras:[0],desc:'Při příchodu do Budoucnosti: dober kartu.'},
{id:'sentinel',name:'Hlídač trhlin',cost:3,power:3,hp:4,eras:[1],desc:'Budoucnost: +1 život.'},
{id:'phantom',name:'Fantom času',cost:2,power:3,hp:2,eras:[0,1,2],desc:'Náhodné období; nešíří se; zaniká po 2 kolech.',phantom:true},
{id:'scar',name:'Trhlina času',cost:2,eras:[0,1,2],desc:'Vytvoř časovou jizvu na soupeřově straně zvoleného období do konce příštího společného kola.',spell:true},
{id:'heal',name:'Obnova kontinuity',cost:2,eras:[0,1,2],desc:'Obnov 3 stability. Volba období není důležitá.',spell:true},
{id:'warden',name:'Strážce hranice',cost:2,power:2,hp:3,eras:[1,2],desc:'Při příchodu do Budoucnosti: +1 síla.'},
{id:'oracle',name:'Věštkyně trhlin',cost:3,power:2,hp:4,eras:[0,2],desc:'Při příchodu do Budoucnosti: dober kartu.'},
{id:'anchor',name:'Časová kotva',cost:3,eras:[0,1,2],desc:'Vyber vlastní neukotvený projev. Ochrání jej před přepsáním historie (ne před přímým útokem).',spell:true},
{id:'epoch',name:'Strážce epoch',cost:3,power:2,hp:5,eras:[0,1],desc:'Při evoluci +1 život. V Budoucnosti získá další +1 život.'},
{id:'assassin',name:'Lovkyně paradoxů',cost:3,power:3,hp:3,eras:[1,2],desc:'Při vyložení: udělí 1 poškození první nepřátelské jednotce ve stejné linii.'},
{id:'root',name:'Kořen času',cost:2,power:1,hp:4,eras:[0],desc:'Při každé evoluci obnoví 1 stabilitu.'},
{id:'lasttitan',name:'Titán poslední éry',cost:6,power:6,hp:6,eras:[2],desc:'Při vyložení: udělí 1 poškození všem nepřátelským projevům v Budoucnosti.'},
{id:'paradox',name:'Vrah paradoxu',cost:5,power:4,hp:3,eras:[2],desc:'Obětuj vlastní neukotvený projev v Minulosti; eliminuj tam nepřátelský projev se silou ≤4. Jen 1× v balíčku.',paradox:true}
];
let state,selectedCard=null,selectedEra=0,selectedUnit=null,attackMode=false,uid=0,matchId="",pendingBattle=null;
const card=id=>CARDS.find(c=>c.id===id), other=p=>1-p;
function deck(){let ids=['guardian','guardian','mage','mage','scout','scout','hunter','hunter','titan','titan','archivist','archivist','sentinel','sentinel','phantom','phantom','scar','scar','heal','heal','warden','anchor','oracle','paradox','epoch','epoch','assassin','assassin','root','root','lasttitan','lasttitan'];for(let i=ids.length-1;i>0;i--){let j=Math.floor(Math.random()*(i+1));[ids[i],ids[j]]=[ids[j],ids[i]]}return ids}
function reset(){turnPlays=[];turnStart=null;phantomEras.clear();document.getElementById('battlePanel').classList.add('hidden');pendingBattle=null;uid=0;matchId="m"+Math.random().toString(36).slice(2,9);state={round:1,turn:0,energy:3,maxEnergy:3,players:[0,1].map(()=>({hp:20,deck:[],hand:[],units:[],scars:[0,0,0]})),log:[],finished:false};state.players.forEach((p,owner)=>{p.deck=deck().map((type,i)=>({type,instanceId:`${matchId}_p${owner+1}_${String(i+1).padStart(3,"0")}`}));for(let i=0;i<4;i++)draw(p)});selectedCard=null;selectedUnit=null;selectedEra=0;write('Začíná první společné kolo.');render();showOverlay('Nová hra','Hráč 1 začíná. Po obou tazích proběhne automatický střet. Karty mají unikátní ID.')}
function draw(p){if(p.deck.length)p.hand.push(p.deck.pop());}
function write(s){state.log.unshift(`Kolo ${state.round}: ${s}`);state.log=state.log.slice(0,70)}
function msg(s){document.getElementById('message').textContent=s}
function me(){return state.players[state.turn]}
function units(p,era){return state.players[p].units.filter(u=>u.era===era)}
function removeUnit(p,id){const arr=state.players[p].units;const target=arr.find(u=>u.id===id);if(!target)return;const remove=new Set([id]);let changed=true;while(changed){changed=false;for(let u of arr)if(u.parent&&remove.has(u.parent)&&!u.anchor&&!remove.has(u.id)){remove.add(u.id);changed=true}}state.players[p].units=arr.filter(u=>!remove.has(u.id));write(`Hráč ${p+1}: zaniklo ${remove.size} časových projevů (${card(target.card).name}).`)}
function addUnit(p,instance,era,parent=null){const id=instance.type,c=card(id),power=parent?Math.ceil(parent.power*1.5):c.power;const u={id:`${instance.instanceId}_t${era}`,instanceId:instance.instanceId,card:id,era,power,hp:c.hp,anchor:false,parent:parent?.id||null,ready:false,attacked:false,born:state.round,phantom:!!c.phantom};if(parent&&id==='epoch')u.hp++;if(parent&&id==='root')state.players[p].hp=Math.min(20,state.players[p].hp+1);if(era===2&&parent){if(id==='guardian')u.hp+=2;if(id==='mage')state.players[p].bonus=(state.players[p].bonus||0)+1;if(id==='scout'||id==='hunter'||id==='warden')u.power+=id==='scout'?2:1;if(id==='sentinel'||id==='epoch')u.hp++;if(id==='archivist'||id==='oracle')draw(state.players[p])}state.players[p].units.push(u);return u}
function playSelected(replay=null,drop=null){if(state.finished||pendingBattle)return;if(selectedCard===null)return msg('Nejdříve vyber kartu.');const p=me(),instance=p.hand[selectedCard],id=instance?.type,c=card(id);if(!c)return;if(p.hand.length===0)return;if(state.energy<c.cost)return msg('Nedostatek energie.');let era=selectedEra;if(!isQuickCard(c)&&!c.eras.includes(era))return msg('Tuto kartu nelze vyložit do zvoleného období.');if(id==='phantom')era=replay?.era??phantomEras.get(instance.instanceId)??Math.floor(Math.random()*3);if(!c.spell&&units(state.turn,era).length>=3)return msg('V tomto období máš už tři projevy.');if(!c.spell&&p.scars[era]>state.round)return msg('Časová jizva brání vyložení jednotky v tomto období.');let sacrifice=null,target=null,anchored=null;if(id==="anchor"){const eligible=p.units.filter(u=>!u.anchor&&!u.phantom);if(!eligible.length)return msg("Nemáš žádný vhodný projev pro ukotvení.");const targetId=replay?.anchor??drop?.unitId;
anchored=replay||drop?eligible.find(u=>u.id===targetId):choose(eligible,"Vyber projev k ukotvení");
if(drop&&!anchored)return msg('Časovou kotvu přetáhni na vlastní projev bez kotvy.');if(!anchored)return;}if(c.paradox){const mine=units(state.turn,0).filter(u=>!u.anchor),foe=units(other(state.turn),0).filter(u=>!u.anchor&&u.power<=4);if(!mine.length||!foe.length)return msg('Paradox vyžaduje neukotvenou vlastní oběť i nepřátelský cíl síly nejvýše 4 v Minulosti.');sacrifice=replay||drop?.sacrifice?mine.find(u=>u.id===(replay?.sacrifice??drop.sacrifice)):choose(mine,'Vyber vlastní jednotku k obětování v Minulosti');if(!sacrifice)return;target=replay||drop?.target?foe.find(u=>u.id===(replay?.target??drop.target)):choose(foe,'Vyber nepřátelský cíl v Minulosti');if(!target)return}
if(!replay){
  if(id==='phantom')phantomEras.set(instance.instanceId,era);
  if(!turnStart)turnStart=structuredClone(state);
  turnPlays.push({id:instance.instanceId,type:id,era,anchor:anchored?.id,sacrifice:sacrifice?.id,target:target?.id});
}
state.energy-=c.cost;p.hand.splice(selectedCard,1);selectedCard=null;if(id==='anchor'){anchored.anchor=true;write(`Hráč ${state.turn+1} zahrál Časovou kotvu na ${card(anchored.card).name} (${ERAS[anchored.era]}).`)}else if(id==='heal'){p.hp=Math.min(20,p.hp+3);write(`Hráč ${state.turn+1} obnovil 3 stability.`)}else if(id==='scar'){state.players[other(state.turn)].scars[era]=Math.max(state.players[other(state.turn)].scars[era],state.round+2);write(`Hráč ${state.turn+1} vytvořil jizvu v období ${ERAS[era]}.`)}else{addUnit(state.turn,instance,era);write(`Hráč ${state.turn+1} vyložil ${c.name} do ${ERAS[era]}.`);
if(id==='assassin'){const foe=units(other(state.turn),era)[0];if(foe){foe.hp--;write('Lovkyně paradoxů zasáhla '+card(foe.card).name+' za 1.');if(foe.hp<=0)removeUnit(other(state.turn),foe.id)}}
if(id==='lasttitan'){for(const foe of [...units(other(state.turn),2)]){foe.hp--;if(foe.hp<=0)removeUnit(other(state.turn),foe.id)}write('Titán poslední éry poškodil nepřátele v Budoucnosti.')}if(c.paradox){removeUnit(state.turn,sacrifice.id);removeUnit(other(state.turn),target.id);p.scars[0]=Math.max(p.scars[0],state.round+2);state.players[other(state.turn)].scars[0]=Math.max(state.players[other(state.turn)].scars[0],state.round+2);write('Zpětný paradox přepsal Minulost a vytvořil dvě jizvy.')}}selectedUnit=null;if(!replay){render();msg('Karta zahrána. Boj proběhne po tahu obou hráčů.')}return true;}
let turnStart=null,turnPlays=[];
const phantomEras=new Map();
function returnPlayedCard(id){
  if(state.finished||pendingBattle||!turnPlays.some(play=>play.id===id))return;
  const previousOrder=me().units.map(unit=>unit.id);
  const previousEra=selectedEra;
  const kept=[];
  const returned=[];
  state=structuredClone(turnStart);
  for(const play of turnPlays){
    selectedCard=me().hand.findIndex(instance=>instance.instanceId===play.id);
    selectedEra=play.era;
    if(play.id!==id&&playSelected(play)===true)kept.push(play);
    else returned.push(card(play.type).name);
  }
  turnPlays=kept;
  if(!kept.length)turnStart=null;
  restoreUnitOrder(previousOrder);
  selectedCard=null;
  selectedUnit=null;
  selectedEra=previousEra;
  write(`Hráč ${state.turn+1} vrátil do ruky: ${returned.join(', ')}.`);
  render();
  msg(returned.length===1?`Vráceno do ruky: ${returned[0]}.`:`Vráceny byly i navazující karty, které už nelze zahrát: ${returned.join(', ')}.`);
}
function restoreUnitOrder(previousOrder){
  // Keep the current relative order of surviving units. Restored units retain their slots.
  const rank=new Map(previousOrder.map((id,index)=>[id,index]));
  const list=me().units;
  for(let era=0;era<ERAS.length;era++){
    const ordered=list.filter(u=>u.era===era&&rank.has(u.id)).sort((a,b)=>rank.get(a.id)-rank.get(b.id));
    let index=0;
    list.forEach((u,slot)=>{if(u.era===era&&rank.has(u.id))list[slot]=ordered[index++];});
  }
}
function canMoveUnit(unit,era){
  if(!unit||unit.era===era||!turnPlays.some(play=>play.id===unit.instanceId))return false;
  const c=card(unit.card);
  return !unit.phantom&&c.eras.includes(era)&&units(state.turn,era).length<3&&me().scars[era]<=state.round;
}
function moveUnitToEra(unitId,era){
  if(state.finished||pendingBattle)return;
  const unit=me().units.find(u=>u.id===unitId);
  if(!canMoveUnit(unit,era))return;
  const oldState=state;
  const oldSelection={card:selectedCard,unit:selectedUnit,era:selectedEra};
  const newId=`${unit.instanceId}_t${era}`;
  const plays=turnPlays.map(play=>{
    if(play.id===unit.instanceId)return {...play,era};
    if(play.anchor===unitId)return {...play,anchor:newId};
    return play;
  });
  state=structuredClone(turnStart);
  for(const play of plays){
    selectedCard=me().hand.findIndex(instance=>instance.instanceId===play.id);
    selectedEra=play.era;
    if(playSelected(play)!==true){
      state=oldState;
      selectedCard=oldSelection.card;
      selectedUnit=oldSelection.unit;
      selectedEra=oldSelection.era;
      return msg('Přesun by zneplatnil některou ze zahraných karet.');
    }
  }
  turnPlays=plays;
  restoreUnitOrder(oldState.players[state.turn].units.map(u=>u.id));
  selectedCard=null;
  selectedUnit=me().units.some(u=>u.id===newId)?newId:null;
  selectedEra=era;
  write(`Hráč ${state.turn+1} přesunul ${card(unit.card).name} do období ${ERAS[era]}.`);
  render();
  msg(`${card(unit.card).name} přesunuta do období ${ERAS[era]}.`);
}
const dragHandlers='onpointerdown="startUnitDrag(event)" onpointermove="trackUnitDrag(event)" onpointerup="finishUnitDrag(event)" onpointercancel="finishUnitDrag(event)" onlostpointercapture="finishUnitDrag(event)"';
function renderPlayedEvents(){
  const container=document.getElementById('playedCards');
  // Include units removed by a later play so their original card can still be recalled.
  const visible=new Set(me().units.map(u=>u.instanceId));
  const plays=turnPlays.filter(play=>!visible.has(play.id));
  container.innerHTML=plays.length?plays.map(play=>
    `<span class="played-event" data-return="${play.id}" ${dragHandlers}>${card(play.type).name}<span class="editable-tag">Zahráno v tomto tahu · lze vrátit</span></span>`).join(''):'<small>Zatím žádná událost.</small>';
}
function choose(arr,title){let options=arr.map((u,i)=>`${i+1}: ${card(u.card).name} (síla ${u.power}, ${ERAS[u.era]})`).join('\n');let s=prompt(`${title}\n${options}\nZadej číslo (Zrušit = bez akce):`);if(s===null)return null;let n=Number(s);return Number.isInteger(n)&&n>=1&&n<=arr.length?arr[n-1]:null}
function selectUnit(p,id){if(state.finished)return;if(p!==state.turn)return msg('Vyber svou jednotku pro změnu pořadí.');selectedUnit=id;selectedCard=null;render();msg('Jednotka vybrána. Šipkami změň pořadí v její časové linii.');}
function moveOrder(direction){
  if(state.finished)return;
  const unit=me().units.find(u=>u.id===selectedUnit);
  if(!unit)return msg('Nejdříve vyber svou jednotku.');
  const lane=units(state.turn,unit.era);
  const target=lane[lane.indexOf(unit)+direction];
  if(!target)return msg('Jednotku nelze posunout dále.');
  reorderUnit(unit.id,target.id);
}
function reorderUnit(sourceId,targetId){
  if(state.finished||pendingBattle||sourceId===targetId)return;
  const list=me().units;
  const source=list.find(u=>u.id===sourceId);
  const target=list.find(u=>u.id===targetId);
  if(!source||!target||source.era!==target.era)return;
  const lane=units(state.turn,source.era);
  const destination=lane.indexOf(target);
  lane.splice(lane.indexOf(source),1);
  lane.splice(destination,0,source);
  let index=0;
  list.forEach((unit,slot)=>{if(unit.era===source.era)list[slot]=lane[index++];});
  selectedUnit=source.id;
  selectedCard=null;
  write(`Hráč ${state.turn+1} změnil pořadí jednotek v období ${ERAS[source.era]}.`);
  render();
  msg(`${card(source.card).name} je nyní na pozici ${destination+1}.`);
}
let unitDrag=null;
function startUnitDrag(event){
  if(!event.isPrimary||event.button!==0||state.finished||pendingBattle)return;
  const source=event.currentTarget;
  source.setPointerCapture(event.pointerId);
  unitDrag={source,pointer:event.pointerId,x:event.clientX,y:event.clientY,active:false,target:null};
}
function trackUnitDrag(event){
  const drag=unitDrag;
  if(!drag||drag.pointer!==event.pointerId)return;
  if(!drag.active&&Math.hypot(event.clientX-drag.x,event.clientY-drag.y)<8)return;
  drag.active=true;
  drag.source.classList.add('order-source');
  const hit=document.elementFromPoint(event.clientX,event.clientY);
  const unit=hit?.closest('[data-unit]');
  const zone=hit?.closest('.side.own');
  const era=Number(zone?.closest('.lane')?.dataset.era);
  const sourceUnit=drag.source.dataset.return&&me().units.find(u=>u.id===drag.source.dataset.unit);
  const destination=zone&&canMoveUnit(sourceUnit,era)?zone:null;
  const target=(drag.source.dataset.return&&hit?.closest('#returnZone'))||destination||
    (unit&&drag.source.dataset.unit&&unit!==drag.source&&unit.parentElement===drag.source.parentElement?unit:null);
  drag.target?.classList.remove('order-target');
  drag.target=target;
  target?.classList.add('order-target');
}
function finishUnitDrag(event){
  const drag=unitDrag;
  if(!drag||drag.pointer!==event.pointerId)return;
  if(event.type==='pointerup')trackUnitDrag(event);
  unitDrag=null;
  drag.source.classList.remove('order-source');
  drag.target?.classList.remove('order-target');
  if(event.type!=='pointerup'||!drag.active)return;
  if(drag.target?.id==='returnZone')returnPlayedCard(drag.source.dataset.return);
  else if(drag.target?.matches('.side.own'))moveUnitToEra(drag.source.dataset.unit,Number(drag.target.closest('.lane').dataset.era));
  else if(drag.target)reorderUnit(drag.source.dataset.unit,drag.target.dataset.unit);
  else{
    const suppressClick=event=>event.stopImmediatePropagation();
    drag.source.addEventListener('click',suppressClick,true);
    setTimeout(()=>drag.source.removeEventListener('click',suppressClick,true),0);
    msg(drag.source.dataset.return?'Kartu můžeš vrátit do ruky. Jednotku pusť na volné místo v povoleném období nebo změň její pořadí.':'Jednotku přetáhni na jinou vlastní jednotku ve stejném období.');
  }
}
function combat(){
const before=state.players.map(p=>p.units.map(u=>({...u}))),hpBefore=state.players.map(p=>p.hp),lastEntry=state.log[0];
write('⚔ Automatický střet na konci společného kola.');const damage=[new Map(),new Map()];let direct=[0,0];
for(let era=0;era<3;era++){const a=units(0,era).filter(u=>u.born<state.round),b=units(1,era).filter(u=>u.born<state.round);for(let i=0;i<Math.max(a.length,b.length);i++){const x=a[i],y=b[i];if(x&&y){damage[0].set(x.id,(damage[0].get(x.id)||0)+y.power);damage[1].set(y.id,(damage[1].get(y.id)||0)+x.power);write(`${ERAS[era]}: ${card(x.card).name} (${x.power}) × ${card(y.card).name} (${y.power}).`)}else if(x){direct[1]++;write(`${ERAS[era]}: Hráč 1 zasahuje stabilitu hráče 2.`)}else if(y){direct[0]++;write(`${ERAS[era]}: Hráč 2 zasahuje stabilitu hráče 1.`)}}}
for(let p=0;p<2;p++){state.players[p].hp-=direct[p];for(const u of state.players[p].units)u.hp-=(damage[p].get(u.id)||0)}
for(let p=0;p<2;p++){const dead=state.players[p].units.filter(u=>u.hp<=0).map(u=>u.id);for(const id of dead)if(state.players[p].units.some(u=>u.id===id))removeUnit(p,id)}
write(`Stabilita po střetu: ${state.players[0].hp} : ${state.players[1].hp}.`);
const losses=before.map((list,p)=>list.filter(u=>!state.players[p].units.some(v=>v.id===u.id)).map(u=>({name:card(u.card).name,card:u.card,era:u.era,reason:(u.hp-(damage[p].get(u.id)||0))<=0?'Poražena v boji':'Zanikla přepsáním času'})));
const events=state.log.slice(0,lastEntry&&state.log.includes(lastEntry)?state.log.indexOf(lastEntry):state.log.length).reverse();
pendingBattle={losses,events,hpBefore,hpAfter:state.players.map(p=>p.hp)};
showBattle();
}
function showBattle(){const b=pendingBattle;if(!b)return;document.getElementById('battleTitle').textContent=`⚔ Vyhodnocení kola ${state.round}`;document.getElementById('battleSummary').textContent=`Stabilita: hráč 1 ${b.hpBefore[0]} → ${b.hpAfter[0]} · hráč 2 ${b.hpBefore[1]} → ${b.hpAfter[1]}`;for(let p=0;p<2;p++){document.getElementById('losses'+p).innerHTML=b.losses[p].length?b.losses[p].map((u,i)=>`<div class="lost-card" style="animation-delay:${i*130}ms"><img src="art/${u.card}.webp" alt=""><span><b>☠ ${u.name}</b><small>${ERAS[u.era]} · ${u.reason}</small></span></div>`).join(''):'<p style="color:#91d4ad">✓ Žádné ztráty</p>'}document.getElementById('battleEvents').innerHTML=b.events.map(e=>`<div>${e.replaceAll('&','&amp;').replaceAll('<','&lt;')}</div>`).join('');document.getElementById('battlePanel').classList.remove('hidden')}
function continueAfterBattle(){document.getElementById('battlePanel').classList.add('hidden');pendingBattle=null;if(state.players.some(p=>p.hp<=0)){finish();return}if(state.round>=10){finish();return}state.round++;propagate();state.turn=0;state.maxEnergy=Math.min(7,3+state.round-1);state.energy=state.maxEnergy+(state.players[0].bonus||0);state.players[0].bonus=0;draw(state.players[0]);render();showOverlay('Nové společné kolo',`Začíná kolo ${state.round}. Časové projevy se rozšířily. Nyní hraje Hráč 1.`)}
function propagate(){for(let p=0;p<2;p++){const player=state.players[p];const snapshot=[...player.units].filter(u=>u.era<2&&!u.phantom).sort((a,b)=>b.era-a.era);for(const u of snapshot){if(!player.units.some(x=>x.id===u.id))continue;if(player.units.some(x=>x.parent===u.id))continue;const dest=u.era+1;if(player.scars[dest]>state.round||units(p,dest).length>=3)continue;const child=addUnit(p,{type:u.card,instanceId:u.instanceId},dest,u);write(`Hráč ${p+1}: ${card(u.card).name} se rozšířil do ${ERAS[dest]} (síla ${child.power}).`)}for(const u of [...player.units])if(u.phantom&&state.round-u.born>=2)removeUnit(p,u.id);for(const u of player.units){u.ready=u.born<state.round;u.attacked=false}}}
function endTurn(){if(state.finished||pendingBattle)return;turnPlays=[];turnStart=null;phantomEras.clear();selectedCard=null;selectedUnit=null;attackMode=false;if(state.turn===0){state.turn=1;state.energy=state.maxEnergy+(state.players[1].bonus||0);state.players[1].bonus=0;draw(state.players[1]);render();showOverlay('Předání tahu','Nyní hraje Hráč 2. Předej mu zařízení; po zavření uvidí pouze své karty.')}else{combat();render()}}
function checkEnd(){if(state.players.some(p=>p.hp<=0))finish()}
function finish(){state.finished=true;let a=state.players[0],b=state.players[1],sa=a.units.reduce((s,u)=>s+u.power,0),sb=b.units.reduce((s,u)=>s+u.power,0);let winner=a.hp===b.hp?(sa===sb?0:(sa>sb?1:2)):(a.hp>b.hp?1:2);write(winner?`Vítěz: Hráč ${winner}.`:'Remíza.');render();showOverlay('Konec zápasu',`${winner?'Vítězí Hráč '+winner:'Remíza'}! Stabilita: ${a.hp} : ${b.hp}. Síla projevů: ${sa} : ${sb}.`)}
function showOverlay(title,body){document.getElementById('overlayTitle').textContent=title;document.getElementById('overlayText').textContent=body;document.getElementById('overlay').classList.remove('hidden')}
function closeOverlay(){document.getElementById('overlay').classList.add('hidden')}
function selectEra(i){selectedEra=i;render();msg(`Vybráno období: ${ERAS[i]}.`)}
function isQuickCard(c){return c.id==='heal'||c.id==='phantom';}
function selectCard(i){
  const c=card(me().hand[i]?.type);
  if(!c)return;
  selectedCard=i;
  selectedUnit=null;
  document.querySelectorAll('.unit.selected').forEach(el=>el.classList.remove('selected'));
  document.querySelectorAll('#hand .card').forEach((el,index)=>el.classList.toggle('selected',index===i));
  msg(isQuickCard(c)?`Dvojklikem zahraješ kartu ${c.name}.`:`Vybrána karta ${c.name}. Přetáhni ji na bojiště nebo zvol období a klikni na Vyložit.`);
}
function quickPlay(i){
  const c=card(me().hand[i]?.type);
  if(!c||!isQuickCard(c))return;
  selectedCard=i;
  playSelected();
}
function render(){const viewer=typeof onlineSeat==="number"?onlineSeat:state.turn;renderPlayedEvents();document.getElementById('stats').innerHTML=`<div class="pill">Kolo <b>${state.round}/10</b></div><div class="pill">Na tahu: <b>Hráč ${state.turn+1}</b></div><div class="pill">⚡ Energie: <b>${state.energy}</b></div><div class="pill">❤️ Hráč 1: <b>${state.players[0].hp}</b></div><div class="pill">❤️ Hráč 2: <b>${state.players[1].hp}</b></div>`;document.getElementById('board').innerHTML=ERAS.map((era,i)=>`<section class="lane" data-era="${i}" ondragover="allowCardDrop(event)" ondragleave="leaveCardDrop(event)" ondrop="dropCard(event)" style="${selectedEra===i?'border-color:#e6be6a;':''}"><h3 onclick="selectEra(${i})" style="cursor:pointer">${era} ${selectedEra===i?'◆':''}</h3><div class="side enemy">${units(other(viewer),i).map(u=>unitHtml(u,other(viewer))).join('')||'<small>Bez jednotek</small>'}${state.players[other(viewer)].scars[i]>state.round?'<small>🩸 Jizva</small>':''}</div><div class="divider" onclick="selectEra(${i})" style="cursor:pointer">⬍ Vybrat období</div><div class="side own dropzone">${units(viewer,i).map(u=>unitHtml(u,viewer)).join('')||'<small>⬇ Sem polož kartu</small>'}${state.players[viewer].scars[i]>state.round?'<small>🩸 Jizva</small>':''}</div></section>`).join('');document.getElementById('hand').innerHTML=state.players[viewer].hand.map((id,i)=>{const c=card(id.type);return `<div draggable="true" ondragstart="startCardDrag(event,${i})" ondragend="clearCardDrag()" onpointerdown="startTouchCard(event,${i})" onpointerup="finishTouchCard(event,${i})" onpointercancel="touchStart=null" ondblclick="quickPlay(${i})" class="card ${selectedCard===i?'selected':''}" onclick="selectCard(${i})"><small>⚡ ${c.cost} · ${isQuickCard(c)?'Dvojklik':c.eras.map(x=>ERAS[x]).join(' / ')}</small><img class="card-art" src="art/${c.id}.webp" alt="Ilustrace: ${c.name}" loading="lazy"><h4>${c.name}</h4><p>${c.desc}</p><small>${c.spell?'Událost':`Síla ${c.power} · Životy ${c.hp}`}</small></div>`}).join('')||'<p>Nemáš žádné karty.</p>';document.getElementById('handcount').textContent=`(${state.players[viewer].hand.length} karet)`;document.getElementById('log').innerHTML=state.log.map(x=>`<div>${x}</div>`).join('')}

function cardDropTarget(hit){
  const lane=hit?.closest('.lane');
  const c=card(me().hand[selectedCard]?.type);
  if(!lane||!c||state.finished||pendingBattle||state.energy<c.cost)return null;
  const era=Number(lane.dataset.era);
  if(!c.eras.includes(era))return null;
  const unitElement=hit.closest('[data-unit]');
  if(c.id==='anchor'){
    const unit=me().units.find(u=>u.id===unitElement?.dataset.unit);
    return unit&&!unit.anchor&&!unit.phantom?{element:unitElement,era,unitId:unit.id}:null;
  }
  if(c.id==='scar')return {element:lane,era};
  const zone=hit.closest('.dropzone');
  if(!zone||(!isQuickCard(c)&&(units(state.turn,era).length>=3||me().scars[era]>state.round)))return null;
  return {element:zone,era};
}
function highlightCardTargets(){
  document.querySelectorAll('.lane,.dropzone,[data-unit]').forEach(el=>{
    const target=cardDropTarget(el);
    if(target?.element===el)el.classList.add(el.matches('[data-unit]')?'card-target':'valid-drop');
  });
}
function startCardDrag(e,i){
  selectedCard=i;
  draggedCard=me().hand[i]?.instanceId;
  e.dataTransfer.effectAllowed='move';
  e.dataTransfer.setData('text/plain',draggedCard||'');
  highlightCardTargets();
}
function clearCardHover(){
  document.querySelectorAll('.lane .drop-hover,.lane.drop-hover').forEach(el=>el.classList.remove('drop-hover'));
}
function clearCardDrag(){
  draggedCard=null;
  clearCardHover();
  document.querySelectorAll('.valid-drop,.card-target').forEach(el=>el.classList.remove('valid-drop','card-target'));
}
function allowCardDrop(e){
  if(!draggedCard)return;
  clearCardHover();
  const target=cardDropTarget(e.target);
  if(!target)return;
  e.preventDefault();
  e.dataTransfer.dropEffect='move';
  target.element.classList.add('drop-hover');
}
function leaveCardDrop(e){
  if(!e.currentTarget.contains(e.relatedTarget))clearCardHover();
}
function playCardAt(hit){
  const target=cardDropTarget(hit);
  if(!target)return msg('Kartu pusť na zvýrazněný cíl.');
  selectedEra=target.era;
  playSelected(null,target);
}
function dropCard(e){
  e.preventDefault();
  const id=e.dataTransfer.getData('text/plain');
  if(id&&id===draggedCard&&me().hand[selectedCard]?.instanceId===id)playCardAt(e.target);
  clearCardDrag();
}
function startTouchCard(e,i){
  if(e.pointerType!=='touch'||!e.isPrimary)return;
  touchStart={id:e.pointerId,x:e.clientX,y:e.clientY};
  selectedCard=i;
  e.currentTarget.setPointerCapture(e.pointerId);
}
function finishTouchCard(e,i){
  if(e.pointerType!=='touch'||touchStart?.id!==e.pointerId)return;
  const distance=Math.hypot(e.clientX-touchStart.x,e.clientY-touchStart.y);
  touchStart=null;
  if(distance<24)return;
  const el=e.currentTarget;
  const suppressClick=event=>event.stopImmediatePropagation();
  el.addEventListener('click',suppressClick,true);
  setTimeout(()=>el.removeEventListener('click',suppressClick,true),0);
  selectedCard=i;
  playCardAt(document.elementFromPoint(e.clientX,e.clientY));
}

function unitHtml(u,p){const controllable=p===state.turn&&(typeof onlineSeat!=="number"||p===onlineSeat);const editable=controllable&&turnPlays.some(play=>play.id===u.instanceId);return `<div class="unit ${p===state.turn&&selectedUnit===u.id?'selected':''}" onclick="selectUnit(${p},'${u.id}')" ${controllable?`data-unit="${u.id}" ${editable?`data-return="${u.instanceId}"`:''} ${dragHandlers}`:''}><img class="unit-art" draggable="false" src="art/${u.card}.webp" alt="" loading="lazy"><div class="name">${card(u.card).name}</div><div class="mini">⚔ ${u.power} · ♥ ${u.hp}</div><div class="mini" title="Unikátní ID projevu">${u.id.split("_").slice(-2).join("_")}</div><div class="tag">${u.anchor?'⚓ Kotva ':''}${u.phantom?'👻 Fantom ':''}${u.born<state.round?'● Bojuje':'○ Nová'}</div>${editable?`<span class="editable-tag" title="Přetažením do ruky kartu vrátíš">${!u.phantom&&card(u.card).eras.length>1?'Vyloženo v tomto tahu · lze přesunout nebo vrátit':'Vyloženo v tomto tahu · lze vrátit'}</span>`:''}</div>`}
reset();
