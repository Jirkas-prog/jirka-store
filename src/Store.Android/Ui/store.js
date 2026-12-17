// UI only. Android owns the trusted catalog, persistence and every package operation.
(() => {
'use strict';
const byId = id => document.getElementById(id);
const root = byId('store'), view = byId('view'), modal = byId('modal');
const wall = ['%%WALL0%%','%%WALL1%%','%%WALL2%%'].map(x => 'data:image/jpeg;base64,' + x);
const mark = 'data:image/png;base64,%%MARK%%';
const paths = {
  grid:'M3 3h7v7H3z M14 3h7v7h-7z M3 14h7v7H3z M14 14h7v7h-7z',
  bell:'M5 10a7 7 0 1 1 14 0c0 5 2 6 2 7H3c0-1 2-2 2-7m4 10q3 3 6 0',
  heart:'M20 5.9a5.4 5.4 0 0 0-7.6 0l-.4.5-.5-.5a5.4 5.4 0 1 0-7.6 7.7l8.1 7.2 8-7.2a5.4 5.4 0 0 0 0-7.7Z',
  prev:'m14.5 5-7 7 7 7', next:'m9 5 7 7-7 7', arrow:'M4 12h16m-7-7 7 7-7 7',
  back:'M20 12H4m7-7-7 7 7 7', close:'M6 6l12 12M6 18 18 6',
  search:'M18 10.5A7.5 7.5 0 1 1 3 10.5a7.5 7.5 0 1 1 15 0Zm-2.2 5.3L21 21',
  settings:'M3 7h5m5 0h8M3 17h10m5 0h3M8 7a2.5 2.5 0 1 0 5 0 2.5 2.5 0 1 0-5 0m5 10a2.5 2.5 0 1 0 5 0 2.5 2.5 0 1 0-5 0',
  install:'M12 3v12m-5-5 5 5 5-5M4 16v3a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-3',
  update:'M5 5v5h5m9 9v-5h-5M5 10a7.5 7.5 0 0 1 14-3M19 14a7.5 7.5 0 0 1-14 3',
  folder:'M3 7V5a1 1 0 0 1 1-1h5l3 3h8a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V8a1 1 0 0 1 1-1Z',
  sort:'M6 4v16m-3-3 3 3 3-3M12 5h9m-9 5h6m-6 5h3',
  check:'m4 12 5 5L20 6', plus:'M12 5v14M5 12h14', globe:'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0ZM3 12h18M12 3c-5 4-5 14 0 18 5-4 5-14 0-18Z',
  layers:'M12 3 2 8l10 5 10-5ZM2 12l10 5 10-5M2 16l10 5 10-5',
  play:'M7 4v16l13-8Z', external:'M14 4h6v6M20 4l-9 9m-1-8H6q-2 0-2 2v11q0 2 2 2h11q2 0 2-2v-4'
};
const svg = key => `<svg aria-hidden="true" viewBox="0 0 24 24"><path d="${paths[key]}"/></svg>`;
const escape = text => String(text == null ? '' : text).replace(/[&<>"']/g, ch =>
  ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'})[ch]);
const button = (cmd,body,cls='',label='',disabled=false,pressed=null) =>
  `<button type="button" class="${cls}" data-cmd="${escape(cmd)}" ${label?'aria-label="'+escape(label)+'"':''} ${disabled?'disabled':''} ${pressed===null?'':'aria-pressed="'+pressed+'"'}>${body}</button>`;
const tool = (cmd,img,label,cls='') => button(cmd,svg(img),'tool '+cls,label);
const send = (command,value='') => { location.href = 'jirkastore://ui/'+command+'?value='+encodeURIComponent(value); };
let model = {lang:'',skin:'',wall:0,version:'',apps:[],favorites:[]};
let favorites = new Set(), apps = [], media = new Map(), tab='home', group=0, page=0, sort=false;
let dialog='', chosen='', query='', busy=false, status='', draft=null, editingSource=false, timer, touch;
let returnTarget='', pendingSwitch='';
const item = id => apps.find(a => a.id === id);
const t = (cs,en) => model.lang === 'en' ? en : cs;
const ready = () => !!model.lang && !!model.skin;
const dock = () => model.skin === 'dock';
const storeName = () => `<span class="brand"><img alt="" src="${mark}">Jirka Store</span>`;
const number = n => `<span class="count">${n}</span>`;
const updateCount = () => apps.filter(a=>a.update).length;
const titles = () => ({home:t('Obchod','Store'),favorites:t('Oblíbené','Favorites'),library:t('Knihovna','Library'),updates:t('Aktualizace','Updates'),search:t('Vyhledávání','Search'),all:t('Všechny aplikace','All apps')});
const groups = () => [t('Vše','All'),t('Tvorba','Design'),t('Nástroje','Tools'),t('Média','Media'),t('Práce','Office')];
// Optional presentation groups only. Anything new in GitHub is immediately browsable and searchable.
function section(a) {
  if (/^(cadcraft|designcraft|photocraft|vectorcraft|freecad-android)$/.test(a.id)) return 1;
  if (/^(effectcraft|filmcraft|lightcraft|soundcraft)$/.test(a.id)) return 3;
  if (/^(deckcraft|gridcraft|pdfcraft|wordcraft)$/.test(a.id)) return 4;
  return 2;
}
function icon(a,flag=false) {
  const img = a.self ? mark : (media.get(a.id)||{}).icon;
  return `<span class="icon" data-img="${escape(a.id)}">${img?'<img src="'+escape(img)+'" alt="">':escape((a.name||'?').slice(0,1))}${flag&&a.update?'<span class="flag">'+svg('update')+'</span>':''}</span>`;
}
function fav(a) {
  return tool('favorite:'+a.id,'heart',favorites.has(a.id)?t('Odebrat z oblíbených','Remove from favorites'):t('Přidat k oblíbeným','Add to favorites'),favorites.has(a.id)?'saved':'unsaved');
}
function choose(prompt,body,help) {
  return `<div class="welcome"><div class="intro"><img src="${mark}" alt=""><b>Jirka Store</b></div><div class="selection">${prompt}${body}<p>${help}</p></div></div>`;
}
function languages() {
  const option = (code,title) => button('language:'+code,
    `<span class="code">${code==='cs'?'ČJ':'EN'}</span><b lang="${code}">${title}</b>${svg('arrow')}`,'lang');
  return choose('<h1>Choose your language</h1><h2 lang="cs">Vyber si jazyk</h2>',
    `<div class="languages">${option('en','English')}${option('cs','Čeština')}</div>`,
    'English &nbsp;·&nbsp; Čeština &nbsp;·&nbsp; v'+escape(model.version));
}
function skins() {
  const preview = (key,title,desc) => button('skin:'+key,
    `<span class="mini ${key}">${Array.from({length:key==='desk'?5:9},(_,i)=>'<i class="c'+i+'"></i>').join('')}</span>
    <span><b>${title}</b><small>${desc}</small></span>${svg('next')}`,'skin');
  return choose('<h1>'+t('Vyber si vzhled','Choose your layout')+'</h1>',
    `<div class="layouts">
     ${preview('dock',t('Dok','Dock'),t('Velké ikony, tapety a oblíbené po ruce.','Large icons, wallpapers and favorite apps at hand.'))}
     ${preview('desk',t('Pracovní stůl','Workspace'),t('Přehledný seznam s rychlými akcemi.','A clean list with quick actions.'))}
     </div>`,
    t('Vzhled i jazyk můžeš kdykoli změnit v nastavení.','You can change your layout and language in Settings.')+
    button('languages',svg('globe')+'English · Čeština','change'));
}
function header() {
  const n=updateCount(), h=titles();
  const head = tab==='home'?storeName():tool('back','back',t('Zpět','Back'))+'<h2>'+h[tab]+'</h2>';
  return `<header>${head}
    ${tab!=='updates'?button('updates',svg('bell')+(n?'<i></i>':''),'tool alert',h.updates+' '+n):''}
    ${tool('settings','settings',t('Nastavení','Settings'))}</header>`;
}
function nav() {
  const n=updateCount(), h=titles();
  return '<nav>'+[['home','grid'],['favorites','heart'],['library','folder'],['updates','update']].map(([key,img]) =>
    button(key,'<span>'+svg(img)+(key==='updates'&&n?'<sup>'+n+'</sup>':'')+'</span>'+h[key],key===tab?'active':'')).join('')+'</nav>';
}
function tabs() {
  return '<div class="tabs">'+groups().map((g,i)=>button('group:'+i,g,group===i?'on':'')).join('')+'</div>';
}
const searchBar = () => button('search',svg('search')+t('Hledat aplikace','Search apps'),'search');
function normalize(str) { return str.normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase(); }
function filtered() {
  let matches = apps;
  if (tab==='favorites') matches=apps.filter(a=>favorites.has(a.id));
  if (tab==='library') matches=apps.filter(a=>a.installed);
  if (tab==='updates') matches=apps.filter(a=>a.update);
  if (tab==='search') {
    const words=normalize(query).trim().split(/\s+/);
    matches=apps.filter(a=>{
      const text=normalize(a.name+' '+a.description+' '+a.id);
      return words.every(w=>text.includes(w));
    });
  }
  if ((tab==='home'||tab==='all') && group) matches=matches.filter(a=>section(a)===group);
  if (sort) matches=matches.slice().sort((a,b)=>a.name.localeCompare(b.name,model.lang));
  return matches;
}
function empty() {
  const msg = !apps.length ? (busy?t('Načítám aplikace…','Loading apps…'):t('Katalog je prázdný','The catalog is empty')) :
    tab==='favorites'?t('Oblíbené si přidáš srdíčkem u aplikace.','Tap the heart next to an app to save it here.'):
    tab==='updates'?t('Vše je aktuální','Everything is up to date'):
    tab==='search'?t('Zkus jiný název nebo funkci.','Try another name or feature.'):t('Žádné aplikace','No apps here');
  return `<div class="empty">${svg(tab==='updates'?'check':tab==='favorites'?'heart':'search')}<b>${msg}</b>
    ${busy||tab==='search'?'':button(tab==='home'?'refresh':'home',tab==='home'?t('Obnovit','Refresh'):titles().home,'pill')}</div>`;
}
function metrics() {
  const w=root.clientWidth, h=root.clientHeight;
  const cols=w>=1000?7:w>=720?6:w>=570?5:w>=460?4:3;
  const rows=w>h && h<590?2:Math.max(3,Math.min(5,Math.floor((h-208)/130)));
  return {cols,rows,per:cols*rows};
}
function dockView() {
  const rows=filtered(), {cols,rows:height,per}=metrics();
  const total=Math.max(1,Math.ceil(rows.length/per));
  page=Math.min(Math.max(0,page),total-1);
  const items=rows.slice(page*per,(page+1)*per);
  const gridRows=total===1?Math.max(1,Math.ceil(items.length/cols)):height;
  const prev = 'page:'+((page+total-1)%total), next='page:'+((page+1)%total);
  const pages=total<=7?Array.from({length:total},(_,i)=>button('page:'+i,'','dot '+(i===page?'active':''),t('Strana ','Page ')+(i+1))).join(''):'<span>'+(page+1)+' / '+total+'</span>';
  const grid=items.map(a=>button('info:'+a.id,icon(a,true)+'<span class="label">'+escape(a.self?'Jirka Store':a.name)+'</span>','tile',a.name)).join('');
  const pinned=Array.from(favorites).map(item).filter(Boolean).slice(0,5);
  return `<div class="glassBody">${searchBar()}${tabs()}
    <section class="pane" id="swipe">
     ${items.length?'<div class="grid" style="--cols:'+cols+';--rows:'+gridRows+'">'+grid+'</div>':empty()}
     ${total>1?'<div class="pages">'+tool(prev,'prev',t('Předchozí','Previous'))+pages+tool(next,'next',t('Další','Next'))+'</div>':''}
    </section>
    <div class="bar">${tool('all','grid',titles().all,'all')}<i></i>
    ${pinned.map(a=>button('info:'+a.id,icon(a),'pin',a.name)).join('')}
    ${pinned.length<3?tool('library','folder',titles().library)+tool('updates','update',titles().updates):''}
    ${pinned.length<5?tool('all','plus',t('Přidat k oblíbeným','Add to favorites'),'add'):''}
    ${tool('favorites','heart',titles().favorites,'hearts')}</div></div>`;
}


function action(a,detail=false) {
  let label,command;
  if (a.update) { label=t('Aktualizovat','Update'); command='install'; }
  else if (a.self) { label=t('Detail','Details'); command='info'; }
  else if (a.kind==='apk' && !a.installed) { label=t('Získat','Get'); command='install'; }
  else if (a.installed) { label=t('Spustit','Open'); command='open'; }
  else if (a.kind==='link') { label=t('Odkaz','Visit'); command='open'; }
  else {label=t('Detail','Details'); command='info';}
  if(detail && command==='info') return '';
  if(detail && command==='install' && !a.update) label=t('Nainstalovat','Install');
  if(detail && command==='open' && a.kind==='link') label=t('Otevřít odkaz','Open link');
  return button(command+':'+a.id, label, 'pill '+(a.update||detail?'primary':'soft')+(detail?' wide':''),label+' · '+a.name,command==='install'&&busy);
}
function row(a) {
  const subtitle=a.update?escape(a.installed)+' → '+escape(a.version):
    a.installed?t('Nainstalováno','Installed')+' · '+escape(a.installed):escape(a.description);
  return `<article class="row">
    ${button('info:'+a.id,icon(a)+'<span class="text"><b>'+escape(a.self?'Jirka Store':a.name)+'</b><small>'+subtitle+'</small></span>','rowName')}
    ${fav(a)}${action(a)}</article>`;
}
function listHTML(rows) {
  return rows.length?'<div class="rows">'+rows.map(row).join('')+'</div>':empty();
}
function listView() {
  const rows=filtered(),home=tab==='home'||tab==='all';
  return `<div class="content" id="scroll">
    ${tab==='search'?'<label class="search">'+svg('search')+'<input autocomplete="off" type="search" id="query" placeholder="'+t('Hledat aplikace','Search apps')+'" value="'+escape(query)+'"></label>':home?searchBar():''}
    <div class="section"><h2>${home?(group?groups()[group]:titles().all):tab==='search'?t('Výsledky','Results'):tab==='library'?t('Nainstalované','Installed'):tab==='updates'?t('K aktualizaci','Available updates'):t('Uložené aplikace','Saved apps')}</h2>
      <span id="total">${number(rows.length)}</span>
      ${button('sort',svg('sort')+(sort?'A–Z':t('Výchozí','Default')),'sort',t('Změnit řazení','Change order'))}</div>
    ${home?tabs():''}
    <div id="results">${listHTML(rows)}</div>
    ${tab==='updates'?button('refresh',svg('update')+t('Zkontrolovat aktualizace','Check for updates'),'pill wide soft','',busy):''}
    <p class="status">${escape(status)}</p>
  </div>${nav()}`;
}
function paint(keep=false) {
  const y=keep && byId('scroll')?byId('scroll').scrollTop:0;
  document.documentElement.lang=model.lang||'en';
  root.className=!ready()?'setup':dock()?'glass':'workspace';
  if (!model.lang||dialog==='languages') view.innerHTML=languages();
  else if(!model.skin) view.innerHTML=skins();
  else view.innerHTML=header()+(tab==='home'&&dock()?dockView():listView());
  if (byId('scroll')) byId('scroll').scrollTop=y;
  const on=document.querySelector('.tabs .on');
  if(on)on.parentElement.scrollLeft=on.offsetLeft-on.parentElement.offsetLeft-on.parentElement.clientWidth/2+on.clientWidth/2;
}
function sheet(title,body,cls='') {
  const close=tool('close','close',t('Zavřít','Close'),'close');
  const top=modal.querySelector('.sheet');
  const y=top?top.scrollTop:0;
  modal.innerHTML=button('close','','shade',t('Zavřít','Close'))+
   `<section class="sheet ${cls}" role="dialog" aria-modal="true" aria-label="${escape(title)}"><div class="sheetHead"><h2>${escape(title)}</h2>${close}</div>${body}</section>`;
  modal.querySelector('.sheet').scrollTop=y;
  view.setAttribute('aria-hidden','true');
  view.inert=true;
  if(!top)modal.querySelector('.close').focus({preventScroll:true});
}
function detail() {
  const a=item(chosen);
  if (!a) {closeSheet();return;}
  const pic=(media.get(a.id)||{}).shot;
  const meta=a.self&&a.installed&&!a.update?a.installed:a.version;
  const desc=a.update?t('Nainstalováno','Installed')+' '+escape(a.installed)+' → '+escape(meta):
    (a.kind==='apk'?'Android · APK':'Android')+(meta&&meta!=='0.0.0'?' · v'+escape(meta):'');
  sheet(t('Detail aplikace','App details'),
   `<div class="identity">${icon(a)}<span class="text"><b>${escape(a.name)}</b><small>${desc}</small></span>${fav(a)}</div>
    ${action(a,true)}
    ${a.update&&!a.self?button('open:'+a.id,t('Spustit stávající verzi','Open installed version'),'pill wide soft'):''}
    ${pic?button('zoom','<img alt="" src="'+escape(pic)+'">','preview',t('Zvětšit náhled','Enlarge preview')):''}
    <p>${escape(a.description)}</p>
    ${a.repository?button('project:'+a.id,svg('external')+t('Projekt na GitHubu','View project on GitHub'),'project'):''}`,'detail');
}
function settings() {
  const h=titles();
  const pair=(key,values,selected)=>'<div class="switch">'+values.map(([id,text])=>button(key+':'+id,text,selected===id?'selected':'','',busy&&key==='language',selected===id)).join('')+'</div>';
  const opt=(cmd,img,text)=>button(cmd,svg(img)+text+svg('next'),'option');
  const swatches=wall.map((uri,i)=>button('wall:'+i,'<img alt="" src="'+uri+'">'+(i===model.wall?svg('check'):''),i===model.wall?'on':'',
    [t('Polární záře','Aurora'),t('Laguna','Lagoon'),t('Meruňka','Apricot')][i])).join('');
  const sourceEdit=editingSource?`<input id="source" type="url" autocomplete="off" spellcheck="false" aria-label="${t('Adresa katalogu','Catalog URL')}" value="${escape(draft==null?model.source:draft)}">
    <div class="actions">${button('default',t('Výchozí','Default'),'pill soft','',busy)}${button('apply',t('Použít','Apply'),'pill primary','',busy)}</div>`:'';
  sheet(t('Nastavení','Settings'),`<div class="settingHead">${storeName()}<small>v${escape(model.version)}</small></div>
    <h3>${t('Jazyk','Language')}</h3>${pair('language',[['en','English'],['cs','Čeština']],model.lang)}
    <h3>${t('Vzhled','Layout')}</h3>${pair('skin',[['dock',t('Dok','Dock')],['desk',t('Pracovní stůl','Workspace')]],model.skin)}
    ${dock()?'<h3>'+t('Tapeta','Wallpaper')+'</h3><div class="swatches">'+swatches+'</div>':''}
    ${opt('favorites','heart',h.favorites)}${opt('library','folder',h.library)}${opt('updates','bell',h.updates+' · '+updateCount())}
    ${button('refresh',svg('update')+t('Obnovit katalog','Refresh catalog'),'option','',busy)}
    ${opt('source','globe',t('Zdroj katalogu','Catalog source'))}
    ${sourceEdit}<p class="status">${escape(status)}</p>`);
}
function closeSheet() {
  dialog='';chosen='';editingSource=false;draft=null;
  modal.innerHTML='';view.inert=false;view.removeAttribute('aria-hidden');
  if(returnTarget){
    const target=Array.from(view.querySelectorAll('button')).find(b=>b.dataset.cmd===returnTarget);
    if(target)target.focus({preventScroll:true});returnTarget='';
  }
}
function zoom() {
  const a=item(chosen),pic=(media.get(chosen)||{}).shot;
  if(!a||!pic)return closeSheet();
  dialog='zoom';
  modal.innerHTML=`<div class="zoom" role="dialog" aria-modal="true"><img src="${escape(pic)}" alt="${escape(a.name)}"></div>${tool('unzoom','close',t('Zpět','Back'),'zoomClose')}`;
  modal.querySelector('button').focus();
}
function redrawDialog() {
  if(dialog==='settings')settings();
  else if(dialog==='info')detail();
  else if(dialog==='zoom')zoom();
}
function go(name) {
  closeSheet();tab=name;group=page=0;query='';paint();
  if(tab==='search'&&byId('query'))byId('query').focus();
}
window.storeBack = () => {
  if(dialog==='languages'){dialog='';paint();return true;}
  if(dialog==='zoom'){dialog='info';detail();return true;}
  if(dialog){closeSheet();return true;}
  if(tab!=='home'||group||page){go('home');return true;}
  return false;
};
window.storeNotice = text => {
  clearTimeout(timer);
  const el=byId('notice');el.textContent=text;el.hidden=!text;
  timer=setTimeout(()=>{el.hidden=true;},3500);
};
window.storeProgress = (text,running) => {
  const changed=busy!==!!running;
  busy=!!running;status=String(text||'');
  const el=byId('progress');
  el.hidden=!busy||!ready();
  if(!el.hidden) {
    if(!el.firstElementChild || changed)el.innerHTML='<span></span>'+tool('cancel','close',t('Zrušit','Cancel'));
    el.firstElementChild.textContent=status||t('Načítám…','Loading…');
  }
  document.querySelectorAll('.status').forEach(e=>e.textContent=status);
  if(changed) {
    document.querySelectorAll('[data-cmd^="install:"],[data-cmd="refresh"],[data-cmd="apply"],[data-cmd="default"],.switch [data-cmd^="language:"]').forEach(b=>b.disabled=busy);
    if(!busy && status && ready()) { if(!apps.length)paint(true);window.storeNotice(status); }
  }
};


window.storeState = data => {
  const prior=model;
  if(prior.lang!==data.lang) {
    window.storeNotice('');
    byId('progress').textContent='';
    status='';
  }
  if(prior.source!==data.source)media.clear();
  model=data;apps=data.apps||[];favorites=new Set(data.favorites||[]);
  const valid=new Set(apps.map(a=>a.id));
  for (const id of media.keys()) if(!valid.has(id))media.delete(id);
  const oldInput=document.activeElement, focus=oldInput&&oldInput.id;
  const cursor=oldInput&&oldInput.selectionStart;
  if (pendingSwitch==='language' && dialog==='languages') dialog='';
  if (!prior.skin && model.skin) sort=false;
  if (model.skin!==prior.skin) {page=group=0;tab='home';query='';}
  if (model.wall!==prior.wall || !root.style.getPropertyValue('--wall'))
    root.style.setProperty('--wall','url("'+wall[model.wall||0]+'")');
  paint(true);
  if(dialog==='info'&&!item(chosen))closeSheet();
  redrawDialog();
  if ((focus==='query'||focus==='source') && byId(focus) && !pendingSwitch) {
    byId(focus).focus({preventScroll:true});
    if(cursor!=null)byId(focus).setSelectionRange(cursor,cursor);
  }
  pendingSwitch='';
};
window.storeMedia = (id,iconData,shotData) => {
  const valid = value => typeof value==='string' && /^data:image\/(?:jpeg|png|webp);base64,[A-Za-z0-9+/=]+$/.test(value) ? value : '';
  const a=item(id);if(!a)return;
  const m={icon:valid(iconData),shot:valid(shotData)};
  media.set(id,m);
  if (m.icon&&!a.self) {
    document.querySelectorAll('[data-img]').forEach(node=>{
      if(node.dataset.img!==id)return;
      const flag=node.querySelector('.flag');
      const img=new Image();img.alt='';img.src=m.icon;node.textContent='';node.appendChild(img);
      if(flag)node.appendChild(flag);
    });
  }
  if(chosen===id && dialog==='info')detail();
};
function act(cmd) {
  const [name,value]=cmd.split(':');
  switch (name) {
    case 'language': case 'skin': case 'wall':
      pendingSwitch=name;send(name,value);break;
    case 'languages':dialog='languages';paint();break;
    case 'settings':dialog='settings';settings();break;
    case 'info':chosen=value;dialog='info';detail();break;
    case 'favorite':send('favorite',value);break;
    case 'close':closeSheet();break;
    case 'zoom':zoom();break;
    case 'unzoom':case 'back':window.storeBack();break;
    case 'page':page=Number(value);paint();break;
    case 'sort':sort=!sort;paint(true);break;
    case 'group':group=Number(value);page=0;paint();break;
    case 'home':case 'updates':case 'favorites':case 'library':case 'all':case 'search':go(name);break;
    case 'source':editingSource=!editingSource;settings();if(editingSource)byId('source').focus();break;
    case 'apply':case 'default': {
      const url=name==='default'?'https://raw.githubusercontent.com/Jirkas-prog/jirka-store/main/catalog/desktop.json':byId('source').value.trim();
      if(!/^https:\/\/[^/\s]+/i.test(url)){window.storeNotice(t('Zadej HTTPS adresu katalogu.','Enter an HTTPS catalog URL.'));break;}
      closeSheet();send('source',url);break;
    }
    case 'refresh':case 'cancel':send(name);break;
    case 'install':case 'open':case 'project':
      if (item(value)) { if(name==='install')closeSheet();send(name,value); }
      break;
  }
}
document.addEventListener('click',event=>{
  const target=event.target.closest('button[data-cmd]');
  if(!target||target.disabled)return;
  if(!dialog&&view.contains(target))returnTarget=target.dataset.cmd;
  act(target.dataset.cmd);
});
document.addEventListener('input',event=>{
  if(event.target.id==='source')draft=event.target.value;
  if(event.target.id!=='query')return;
  query=event.target.value;
  const rows=filtered();
  byId('results').innerHTML=listHTML(rows);byId('total').innerHTML=number(rows.length);byId('scroll').scrollTop=0;
});
document.addEventListener('keydown',e=>{
  if(e.key==='Escape'){e.preventDefault();window.storeBack();}
  if(dialog||!byId('swipe')||!['ArrowLeft','ArrowRight'].includes(e.key))return;
  const buttons=document.querySelectorAll('.pages .tool');
  if(buttons.length===2)buttons[e.key==='ArrowRight'?1:0].click();
});
view.addEventListener('touchstart',e=>{
  touch=e.touches.length===1 && e.target.closest('#swipe')?[e.touches[0].clientX,e.touches[0].clientY]:null;
},{passive:true});
view.addEventListener('touchend',e=>{
  if(!touch)return;
  const dx=e.changedTouches[0].clientX-touch[0],dy=e.changedTouches[0].clientY-touch[1];touch=null;
  if(Math.abs(dx)<48 || Math.abs(dx)<Math.abs(dy)*1.3)return;
  const buttons=document.querySelectorAll('.pages .tool');
  if(buttons.length===2){e.preventDefault();buttons[dx<0?1:0].click();}
},{passive:false});
view.addEventListener('touchcancel',()=>{touch=null;});
window.addEventListener('resize',()=>{if(ready()&&dock()&&tab==='home'&&!dialog)paint(true);});
})();
