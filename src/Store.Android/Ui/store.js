// UI only. Android owns the trusted catalog, persistence and every package operation.
(() => {
'use strict';
const byId = id => document.getElementById(id);
// The original Android 7 WebView exposes array-like, non-iterable DOM collections.
const selectAll = (node,selector) => Array.from(node.querySelectorAll(selector));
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
let dialog='', chosen='', query='', busy=false, status='', draft=null, editingSource=false, timer;
let returnTarget='', pendingSwitch='';
const motionPreference=matchMedia('(prefers-reduced-motion: reduce)');
const reduced=()=>!!model.reduceMotion || motionPreference.matches;
const clamp=(x,low,high)=>Math.max(low,Math.min(x,high));
const ease='cubic-bezier(.2,.8,.2,1)';
function animate(node,frames,ms,curve=ease) {
  if(!node || reduced() || !node.animate)return;
  return node.animate(frames,{duration:ms,easing:curve});
}
function setMotion() {
  if(reduced())root.setAttribute('data-static','');
  else root.removeAttribute('data-static');
  if(!reduced())return;
  if (root.getAnimations)root.getAnimations({subtree:true}).forEach(a=>a.cancel());
  if (slide)finishSlide(slide.goal);
}
if(motionPreference.addEventListener)motionPreference.addEventListener('change',setMotion);
else motionPreference.addListener(setMotion);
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
  const saved=favorites.has(a.id);
  return tool('favorite:'+a.id,'heart',(saved?t('Odebrat z oblíbených','Remove from favorites'):t('Přidat k oblíbeným','Add to favorites'))+' · '+a.name,saved?'saved':'unsaved');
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
function filtered(category=group) {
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
  if ((tab==='home'||tab==='all') && category) matches=matches.filter(a=>section(a)===category);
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
function gridPage(rows,index,size) {
  const items=rows.slice(index*size.per,(index+1)*size.per);
  const tiles=items.map(a=>button('info:'+a.id,icon(a,true)+'<span class="label">'+escape(a.self?'Jirka Store':a.name)+'</span>','tile',a.name)).join('');
  return '<div class="grid">'+tiles+'</div>';
}
function dockView() {
  const rows=filtered(), size=metrics();
  const total=Math.max(1,Math.ceil(rows.length/size.per));
  page=clamp(page,0,total-1);
  const gridRows=total===1?Math.max(1,Math.ceil(rows.length/size.cols)):size.rows;
  const pages=total<=7?Array.from({length:total},(_,i)=>button('page:'+i,'','dot '+(i===page?'active':''),t('Strana ','Page ')+(i+1))).join(''):'<span>'+(page+1)+' / '+total+'</span>';
  const pinned=Array.from(favorites).map(item).filter(Boolean).slice(0,5);
  return `<div class="glassBody">${searchBar()}${tabs()}
    <section class="pane" id="swipe" data-pages="${total}">
     ${rows.length?'<div class="viewport" style="--cols:'+size.cols+';--rows:'+gridRows+'">'+gridPage(rows,page,size)+'</div>':empty()}
     ${total>1?'<div class="pages">'+tool('page:prev','prev',t('Předchozí','Previous'))+pages+tool('page:next','next',t('Další','Next'))+'</div>':''}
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
  resetMovement();
  const y=keep && byId('scroll')?byId('scroll').scrollTop:0;
  document.documentElement.lang=model.lang||'en';
  root.className=!ready()?'setup':dock()?'glass':'workspace';
  if (!model.lang||dialog==='languages') view.innerHTML=languages();
  else if(!model.skin) view.innerHTML=skins();
  else view.innerHTML=header()+(tab==='home'&&dock()?dockView():listView());
  if (byId('scroll')) byId('scroll').scrollTop=y;
  const on=document.querySelector('.tabs .on');
  const active=view.querySelector('.pages .active');
  if(active)active.setAttribute('aria-current','page');
  if(on)on.setAttribute('aria-current','true');
  if(on)on.parentElement.scrollLeft=on.offsetLeft-on.parentElement.offsetLeft-on.parentElement.clientWidth/2+on.clientWidth/2;
}
function sheet(title,body,cls='') {
  const close=tool('close','close',t('Zavřít','Close'),'close');
  const top=modal.querySelector('.sheet');
  const y=top?top.scrollTop:0;
  const focused=top&&top.contains(document.activeElement)?document.activeElement.dataset.cmd:'';
  modal.innerHTML=button('close','','shade',t('Zavřít','Close'))+
   `<section class="sheet ${cls}" role="dialog" aria-modal="true" aria-label="${escape(title)}"><div class="sheetHead"><h2>${escape(title)}</h2>${close}</div>${body}</section>`;
  const panel=modal.querySelector('.sheet');
  panel.scrollTop=y;
  view.setAttribute('aria-hidden','true');
  view.inert=true;
  if(!top){
    modal.querySelector('.close').focus({preventScroll:true});
    animate(panel,[{transform:'translateY(44px) scale(.98)',opacity:.35},{transform:'none',opacity:1}],280);
    animate(modal,[{backgroundColor:'rgba(13,7,38,0)'},{backgroundColor:'rgba(13,7,38,.41)'}],205);
  } else if(focused) {
    const target=selectAll(panel,'button').find(b=>b.dataset.cmd===focused);
    (target||panel.querySelector('.close')).focus({preventScroll:true});
  }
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
const motionChoices = [
  ['flow', 'Plynutí', 'Flow', '<path d="M3 11h8m-9 5h5m-2 5h6M18 7h9a4 4 0 0 1 4 4v12a4 4 0 0 1-4 4H15a4 4 0 0 1-4-4v-3"/><path d="M14 16h11m-5-5 5 5-5 5" stroke-width="2.1"/>'],
  ['cards', 'Karty', 'Cards', '<rect x="6" y="8" width="18" height="22" rx="4" transform="rotate(-13 15 19)" fill="currentColor" fill-opacity=".09"/><rect x="13" y="5" width="17" height="22" rx="4" transform="rotate(10 22 17)" fill="#e1faf5"/><path d="m18 13 7 1.4m-8 3.2 5 1"/>'],
  ['cube', 'Kostka', 'Cube', '<path d="m18 3 13 7v15l-13 8-13-8V10Z" fill="currentColor" fill-opacity=".06"/><path d="m5 10 13 8 13-8M18 18v15"/><path d="m18 18 13-8v15l-13 8Z" fill="currentColor" fill-opacity=".18"/>'],
  ['wave', 'Vlna', 'Wave', '<path d="M3 11Q10 3 18 10t15-1M3 19q7-8 15-1t15-1M3 27q7-8 15-1t15-1" stroke-width="2.1"/>']
];
function motionPicker() {
  const title=t('Animace při posouvání','Swipe animations');
  const current=model.motionStyle||'flow';
  const options=motionChoices.map(([key,cs,en,icon])=>
    `<button type="button" data-cmd="motionStyle:${key}" data-motion-style="${key}" aria-pressed="${current===key}">
      <svg viewBox="0 0 36 36" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">${icon}</svg>
      <span>${t(cs,en)}</span>${current===key?svg('check'):''}</button>`).join('');
  return `<h3 id="motionTitle">${title}</h3><div class="motionChoices" role="group" aria-labelledby="motionTitle">${options}</div>
    <p class="motionMuted">${t('Android omezuje pohyb. Výběr se projeví po zapnutí animací.','Motion is reduced. Your choice takes effect when animations are enabled.')}</p>`;
}
function previewChoice() {
  const key=model.motionStyle;
  const icon=modal.querySelector('.motionChoices [aria-pressed=true] svg');
  if(!icon || reduced())return;
  const preview={
    flow:['translateX(-8px)','translateX(3px)'],
    cards:['rotate(-22deg) translateX(-6px)','rotate(7deg)'],
    cube:['perspective(70px) rotateY(-82deg)','perspective(70px) rotateY(15deg)'],
    wave:['translateY(4px)','translateY(-5px)']
  }[key];
  if(preview)animate(icon,[{transform:preview[0]},{transform:preview[1],offset:.55},{transform:'none'}],410);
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
    ${motionPicker()}
    ${dock()?'<h3>'+t('Tapeta','Wallpaper')+'</h3><div class="swatches">'+swatches+'</div>':''}
    ${opt('favorites','heart',h.favorites)}${opt('library','folder',h.library)}${opt('updates','bell',h.updates+' · '+updateCount())}
    ${button('refresh',svg('update')+t('Obnovit katalog','Refresh catalog'),'option','',busy)}
    ${opt('source','globe',t('Zdroj katalogu','Catalog source'))}
    ${sourceEdit}<p class="status">${escape(status)}</p>`);
}
function closeSheet(from='none') {
  dialog='';chosen='';editingSource=false;draft=null;
  const panel=modal.querySelector('.sheet');
  if(panel&&!reduced()&&panel.animate){
    const copy=document.createElement('div');
    copy.className='leaving';
    copy.setAttribute('aria-hidden','true');copy.inert=true;
    root.appendChild(copy);copy.appendChild(panel);
    selectAll(panel,'[data-cmd],[id]').forEach(n=>{n.removeAttribute('data-cmd');n.removeAttribute('id');});
    animate(panel,[{transform:from},{transform:'translateY(102%)'}],215,'cubic-bezier(.36,0,.7,.5)');
    const fade=animate(copy,[{opacity:1},{opacity:0}],205);
    fade.onfinish=fade.oncancel=()=>copy.remove();
  }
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
  animate(modal.querySelector('.zoom img'),[{transform:'scale(.88)',opacity:.5},{transform:'none',opacity:1}],240);
}
function redrawDialog() {
  if(dialog==='settings')settings();
  else if(dialog==='info')detail();
  else if(dialog==='zoom')zoom();
}
function reveal(node,dir) {
  if(!node||reduced())return;
  const list=node.matches('#results,.viewport,.content,.glassBody');
  if(list&&model.motionStyle==='wave') {
    const rows=node.querySelectorAll('.row,.tile');
    if(rows.length) {
      // Only animate the first visible rows, even in a very large catalog.
      for(let i=0;i<Math.min(rows.length,18);i++) {
        const shift=`translate3d(${dir*44}px,8px,0) scale(.96)`;
        const delay=Math.min(i,6)*22;
        rows[i].animate([{transform:shift,opacity:0},{transform:'none',opacity:1}],
          {duration:255,delay,fill:'backwards',easing:ease});
      }
      return;
    }
  }
  let start=`translate3d(${dir*30}px,0,0)`;
  if(list&&model.motionStyle==='cards')start=`translate3d(${dir*48}px,11px,0) scale(.94) rotate(${dir*3}deg)`;
  if(list&&model.motionStyle==='cube')start=`perspective(920px) translateX(${dir*17}%) rotateY(${dir*42}deg)`;
  animate(node,[{transform:start,opacity:.35},{transform:'none',opacity:1}],list?285:240);
}
function glideSelection(oldBox,node) {
  if(!oldBox||!node||reduced())return;
  const box=node.getBoundingClientRect();
  if(!box.width||Math.abs(oldBox.left-box.left)<1)return;
  const highlight=document.createElement('i');
  highlight.className='glider';
  const color=getComputedStyle(node).backgroundColor;
  highlight.style.background=color;
  node.style.backgroundColor='transparent';node.insertBefore(highlight,node.firstChild);
  const line=animate(highlight,[{transform:'translateX('+(oldBox.left-box.left)+'px) scaleX('+(oldBox.width/box.width)+')'},{transform:'none'}],250);
  const clear=()=>{highlight.remove();node.style.removeProperty('background-color');};
  if(line)line.onfinish=line.oncancel=clear;else clear();
}
function changeGroup(index) {
  if(group===index)return;
  const before=view.querySelector('.tabs .on').getBoundingClientRect();
  const dir=Math.sign(index-group);
  group=index;page=0;paint();
  glideSelection(before,view.querySelector('.tabs .on'));
  reveal(view.querySelector('.viewport,#results'),dir);
}
function go(name) {
  const order=['home','all','favorites','library','updates','search'];
  const dir=Math.sign(order.indexOf(name)-order.indexOf(tab));
  const active=view.querySelector('nav .active span');
  const before=active&&active.getBoundingClientRect();
  closeSheet();tab=name;group=page=0;query='';paint();
  if(dir)reveal(view.querySelector('.content,.glassBody'),dir);
  glideSelection(before,view.querySelector('nav .active span'));
  if(tab==='search'&&byId('query'))byId('query').focus();
}
window.storeBack = () => {
  if(slide||drag&&drag.locked){resetMovement();flushState();return true;}
  if(dialog==='languages'){dialog='';paint();return true;}
  if(dialog==='zoom'){dialog='info';detail();return true;}
  if(dialog){closeSheet();return true;}
  if(tab==='home'&&page&&!group&&byId('swipe')){turnPage('0');return true;}
  if(tab==='home'&&group){changeGroup(0);return true;}
  if(tab!=='home'||group||page){go('home');return true;}
  return false;
};
window.storeNotice = (text,ms=3500) => {
  clearTimeout(timer);
  const el=byId('notice');el.textContent=text;el.hidden=!text;
  if(text)animate(el,[{opacity:0,transform:'translate(-50%,9px)'},{opacity:1,transform:'translate(-50%,0)'}],175);
  timer=setTimeout(()=>{el.hidden=true;},ms);
};
window.storeProgress = (text,running) => {
  const changed=busy!==!!running;
  busy=!!running;status=String(text||'');
  const el=byId('progress');
  el.hidden=!busy||!ready();
  if(!el.hidden) {
    if(!el.firstElementChild || changed)el.innerHTML='<span></span>'+tool('cancel','close',t('Zrušit','Cancel'));
    el.firstElementChild.textContent=status||t('Načítám…','Loading…');
    const percent=/(\d{1,3})(?:[.,]\d+)?\s*%/.exec(status);
    const bytes=/(\d+(?:\.\d+)?)\s*MB\s*\/\s*(\d+(?:\.\d+)?)\s*MB/i.exec(status.replace(/,/g,'.'));
    const done=percent?+percent[1]:bytes&&+bytes[2]>0?100*+bytes[1]/+bytes[2]:null;
    el.classList.toggle('measured',done!==null);
    el.style.setProperty('--done',done===null?'34%':clamp(done,0,100)+'%');
  }
  selectAll(document,'.status').forEach(e=>e.textContent=status);
  if(changed) {
    selectAll(document,'[data-cmd^="install:"],[data-cmd="refresh"],[data-cmd="apply"],[data-cmd="default"],.switch [data-cmd^="language:"]').forEach(b=>b.disabled=busy);
    if(!busy && status && ready()) { if(!apps.length)paint(true);window.storeNotice(status); }
  }
};


window.storeState = data => {
  if(pendingState && pendingState.source!==data.source)pendingMedia.clear();
  if((slide||drag&&drag.locked)&&!data.reduceMotion){pendingState=data;return;}
  pendingState=null;
  const prior=model;
  if(prior.lang!==data.lang) {
    window.storeNotice('');
    byId('progress').textContent='';
    status='';
  }
  const prevFavorites=favorites;
  if(prior.source!==data.source)media.clear();
  model=data;apps=data.apps||[];favorites=new Set(data.favorites||[]);
  setMotion();
  const valid=new Set(apps.map(a=>a.id));
  for (const id of media.keys()) if(!valid.has(id))media.delete(id);
  for (const [id,pictures] of pendingMedia) if(valid.has(id))media.set(id,pictures);
  pendingMedia.clear();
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
  if(dialog==='settings' && pendingSwitch==='motionStyle')previewChoice();
  if(lastFavorite&&prevFavorites.has(lastFavorite)!==favorites.has(lastFavorite)) {
    const id=lastFavorite,added=favorites.has(id);
    lastFavorite='';
    const target=selectAll((dialog?modal:view),'[data-cmd]').find(b=>b.dataset.cmd==='favorite:'+id);
    if(target)animate(target.querySelector('svg'),[{transform:'scale(.65)'},{transform:'scale(1.34)',offset:.42},{transform:'scale(1)'}],280);
    const a=item(id);
    if(a)window.storeNotice(a.name+' · '+(added?t('Přidáno do oblíbených','Added to favorites'):t('Odebráno z oblíbených','Removed from favorites')),1550);
  }
  if(!dialog&&prior.lang!==model.lang)reveal(view.querySelector('.selection'),1);
  if(!dialog&&prior.skin!==model.skin)reveal(view.querySelector('.glassBody,.content'),1);
  if ((focus==='query'||focus==='source') && byId(focus) && !pendingSwitch) {
    byId(focus).focus({preventScroll:true});
    if(cursor!=null)byId(focus).setSelectionRange(cursor,cursor);
  }
  pendingSwitch='';
};
window.storeMedia = (id,iconData,shotData) => {
  const valid = value => typeof value==='string' && /^data:image\/(?:jpeg|png|webp);base64,[A-Za-z0-9+/=]+$/.test(value) ? value : '';
  const m={icon:valid(iconData),shot:valid(shotData)};
  if(pendingState){
    if(pendingState.apps.some(a=>a.id===id))pendingMedia.set(id,m);
    return;
  }
  const a=item(id);if(!a)return;
  media.set(id,m);
  if (m.icon&&!a.self) {
    selectAll(document,'[data-img]').forEach(node=>{
      if(node.dataset.img!==id)return;
      const flag=node.querySelector('.flag');
      const img=new Image();img.alt='';img.src=m.icon;node.textContent='';node.appendChild(img);
      if(flag)node.appendChild(flag);
    });
  }
  if(chosen===id && dialog==='info'&&!(drag&&drag.locked))detail();
};
function act(cmd) {
  const [name,value]=cmd.split(':');
  switch (name) {
    case 'language': case 'skin': case 'wall': case 'motionStyle':
      pendingSwitch=name;send(name,value);break;
    case 'languages':dialog='languages';paint();break;
    case 'settings':dialog='settings';settings();break;
    case 'info':chosen=value;dialog='info';detail();break;
    case 'favorite':lastFavorite=value;send('favorite',value);break;
    case 'close':closeSheet();break;
    case 'zoom':zoom();break;
    case 'unzoom':case 'back':window.storeBack();break;
    case 'page':turnPage(value);break;
    case 'sort':sort=!sort;paint(true);reveal(byId('results'),sort?1:-1);break;
    case 'group':changeGroup(Number(value));break;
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
  if(!target||target.disabled||!root.contains(target)||target.closest('.leaving'))return;
  if(slide&&!target.closest('.pages')){
    const inside=!!target.closest('.viewport');
    finishSlide(slide.goal);
    if(inside)return;
  }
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
  if(e.key==='Escape'){e.preventDefault();window.storeBack();return;}
  if(dialog||!byId('swipe')||!['ArrowLeft','ArrowRight'].includes(e.key)||e.target instanceof HTMLInputElement)return;
  const buttons=document.querySelectorAll('.pages .tool');
  if(buttons.length===2)buttons[e.key==='ArrowRight'?1:0].click();
});
// Move only the current page and one neighbor. Pixel travel follows the pointer;
// release uses recent velocity, with the original page retained on cancellation.
let slide=null, drag=null, blockClickUntil=0, pendingState=null;
const pendingMedia=new Map();
let raf=0, lastFavorite='', queueDirection=0;
function pageCount(){const pane=byId('swipe');return pane?Number(pane.dataset.pages):1;}
function beginSlide() {
  const box=view.querySelector('.viewport');
  if(!box)return null;
  const front=box.firstElementChild;
  return slide={box,front,style:model.motionStyle||'flow',width:Math.max(1,box.clientWidth),size:metrics(),rows:filtered(),
    count:pageCount(),dots:selectAll(view,'.pages .dot'),progress:0,
    dir:0,to:page,goal:0,back:null};
}
function neighbor(s,dir,index) {
  const to=index==null?(page+dir+s.count)%s.count:index;
  if(s.dir===dir&&s.to===to)return;
  s.to=to;s.dir=dir;
  if(s.back)s.back.remove();
  s.back=null;
  if(s.count<2)return;
  s.box.insertAdjacentHTML('beforeend',gridPage(s.rows,to,s.size));
  s.back=s.box.lastElementChild;
  s.back.setAttribute('aria-hidden','true');
  s.back.inert=true;
  selectAll(s.back,'button').forEach(b=>b.tabIndex=-1);
}
function positionPages(s,p) {
  const {front:a, back:b, dir:d, width:w}=s;
  const depth=Math.sin(Math.PI*p);
  if(!b || s.style==='flow') {
    const scale=1-.045*depth;
    a.style.transform=`translate3d(${-d*p*100}%,0,0) scale(${scale})`;
    if(b)b.style.transform=`translate3d(${d*(1-p)*100}%,0,0) scale(${scale})`;
  } else if(s.style==='cards') {
    a.style.zIndex='2';b.style.zIndex='1';
    a.style.transform=`translate3d(${-d*p*110}%,${-3*depth}%,0) rotate(${-d*p*8}deg)`;
    b.style.transform=`translate3d(${d*(1-p)*9}%,${2.2*(1-p)}%,0) scale(${.86+.14*p})`;
    b.style.opacity=String(Math.min(1,2.4*p));
    for(const node of [a,b]) {
      const ink=Math.min(1,(node===a?p:1-p)*6);
      node.style.borderRadius='25px';
      node.style.background=`linear-gradient(155deg,rgba(49,120,128,${ink}),rgba(40,56,95,${ink}))`;
      node.style.boxShadow=`0 7px 22px rgba(8,19,51,${.28*depth})`;
    }
  } else if(s.style==='cube') {
    const face=(node,angle,alpha)=>{
      node.style.transform=`perspective(${w*2.7}px) translateZ(${-w*.5}px) rotateY(${angle}deg) translateZ(${w*.5}px)`;
      node.style.backfaceVisibility='hidden';
      node.style.background=`linear-gradient(130deg,rgba(255,255,255,${.18*depth}),rgba(56,24,51,${alpha*.45}))`;
      node.style.opacity=String(1-Math.pow(alpha,5));
      node.style.boxShadow=`inset 0 0 0 1px rgba(255,255,255,${.47*depth})`;
    };
    face(a,-90*d*p,p);face(b,90*d*(1-p),1-p);
  } else {
    const {cols,rows}=s.size;
    for(const [grid,to] of [[a,0],[b,1]]) {
      const tiles=grid.children;
      for(let i=0;i<tiles.length;i++) {
        const row=Math.floor(i/cols),col=i%cols;
        const lead=.48-row/Math.max(1,rows-1)+.055*(d>0?1-col:col-1);
        const f=clamp(p+lead*2.08*p*(1-p),0,1);
        const wave=Math.sin(f*Math.PI);
        tiles[i].style.transition='none';
        tiles[i].style.transform=`translate3d(${(to-f)*d*w}px,${-13*wave}px,0) scale(${1-.15*wave})`;
      }
    }
  }
  byId('wallpaper').style.setProperty('--shift',(-10*d*depth)+'px');
}
function drawSlide(s,position,index) {
  const sign=Math.sign(position)||s.dir||1;
  neighbor(s,sign,index);
  s.progress=clamp(position,-1,1);
  if(reduced())return;
  const p=Math.abs(s.progress);
  positionPages(s,p);
  for(const [i,dot] of s.dots.entries()){
    if(i===page||i===s.to)dot.style.setProperty('--weight',i===page?1-p:p);
    else dot.style.removeProperty('--weight');
  }
}
function resetMovement() {
  cancelAnimationFrame(raf);raf=0;queueDirection=0;
  if(slide) {
    if(slide.back)slide.back.remove();
    slide.front.removeAttribute('style');
    if(slide.style==='wave') {
      for(const tile of Array.from(slide.front.children)) {
        tile.style.removeProperty('transform');
        tile.style.removeProperty('transition');
      }
    }
    slide.dots.forEach(d=>d.style.removeProperty('--weight'));
    byId('wallpaper').style.removeProperty('--shift');
    slide=null;
  }
  if(drag) {
    if(drag.locked||drag.interrupted)blockClickUntil=Infinity;
    drag.node.style.removeProperty('transform');
    drag.node.style.removeProperty('opacity');
    modal.style.removeProperty('background-color');
    drag=null;
  }
  root.removeAttribute('data-drag');
}
function finishSlide(commit) {
  const s=slide, queued=queueDirection;
  if(!s)return;
  if(commit&&s.back) {
    const keyboard=s.front.contains(document.activeElement)&&document.activeElement.matches(':focus-visible');
    page=s.to;
    s.front.remove();
    s.front=s.back;s.back=null;
    s.front.inert=false;s.front.removeAttribute('aria-hidden');
    selectAll(s.front,'button').forEach(b=>b.removeAttribute('tabindex'));
    if(keyboard)s.front.querySelector('button').focus({preventScroll:true});
    s.dots.forEach((d,i)=>{
      d.classList.toggle('active',i===page);
      if(i===page)d.setAttribute('aria-current','page');else d.removeAttribute('aria-current');
    });
    const text=view.querySelector('.pages>span');
    if(text)text.textContent=(page+1)+' / '+s.count;
    byId('announcement').textContent=t('Strana ','Page ')+(page+1)+t(' z ',' of ')+s.count;
  }
  resetMovement();
  flushState();
  if(queued)turnPage(queued>0?'next':'prev');
}
function settle(s,commit,speed=0) {
  cancelAnimationFrame(raf);
  s.goal=commit&&s.count>1?s.dir:0;
  const from=s.progress, distance=Math.abs(s.goal-from);
  if(reduced()||distance<.002)return finishSlide(s.goal);
  const duration=clamp(115+distance*260-65*Math.abs(speed),115,370);
  const index=s.to, start=performance.now();
  function frame(now) {
    if(slide!==s)return;
    const t=clamp((now-start)/duration,0,1);
    const k=1-Math.pow(1-t,3.3);
    drawSlide(s,from+(s.goal-from)*k,index);
    if(t<1)raf=requestAnimationFrame(frame);else finishSlide(s.goal);
  }
  raf=requestAnimationFrame(frame);
}
function turnPage(target) {
  if(!byId('swipe')||pageCount()<2)return;
  const dir=target==='next'?1:target==='prev'?-1:Math.sign(Number(target)-page);
  if(slide) {
    if(target==='prev'||target==='next') {
      if(slide.goal===-dir){queueDirection=0;settle(slide,false);}
      else queueDirection=dir;
      return;
    }
    finishSlide(false);
  }
  if(!dir)return;
  const s=beginSlide();
  neighbor(s,dir,/^\d+$/.test(target)?Number(target):null);
  settle(s,true);
}
function flushState(){
  if(!pendingState||drag||slide)return;
  const next=pendingState;pendingState=null;
  window.storeState(next);
}
function startGesture(e) {
  if(!e.isPrimary){if(drag)endGesture(null,true);return;}
  blockClickUntil=0;
  if(e.button!==0||e.target.closest('.close,input'))return;
  const sheet=e.target.closest('.sheetHead')&&e.target.closest('.sheet');
  const grid=!dialog&&e.target.closest('.viewport');
  const list=!dialog&&(tab==='home'||tab==='all')&&e.target.closest('#results');
  const node=sheet||grid||list;
  if(!node||drag)return;
  const now=performance.now();
  drag={id:e.pointerId,node,kind:sheet?'sheet':grid?'page':'group',x:e.clientX,y:e.clientY,
    size:sheet?node.offsetHeight:node.clientWidth,time:now,last:0,v:0,axis:sheet?'y':'x',locked:false};
  if(grid&&slide) {
    // Grabbing a moving page freezes it at the exact position under the finger.
    cancelAnimationFrame(raf);queueDirection=0;
    drag.interrupted=slide.dir;
  }
}
function moveGesture(e) {
  const d=drag;
  if(!d||e.pointerId!==d.id)return;
  const dx=e.clientX-d.x,dy=e.clientY-d.y;
  const along=d.axis==='x'?dx:dy,across=d.axis==='x'?dy:dx;
  if(!d.locked) {
    if(Math.max(Math.abs(along),Math.abs(across))<7)return;
    if(Math.abs(along)<Math.abs(across)*1.18) {
      blockClickUntil=performance.now()+240;endGesture(e,true);return;
    }
    d.locked=true;
    if(d.node.hasPointerCapture && !d.node.hasPointerCapture(d.id)) {
      try {d.node.setPointerCapture(d.id);} catch (_) { /* A pointer cancelled by the system may already be gone. */ }
    }
    root.setAttribute('data-drag',d.kind);
    if(d.kind==='page') {
      cancelAnimationFrame(raf);queueDirection=0;
      const s=slide||beginSlide();
      d.offset=s.progress;s.goal=0;
    }
    if(d.kind==='sheet' && d.node.getAnimations)d.node.getAnimations().forEach(a=>a.finish());
  }
  const now=performance.now(),dt=now-d.time;
  if(dt>0) {
    const sample=(along-d.last)/Math.max(5,dt);
    d.v=dt>90?sample:.32*d.v+.68*sample;
    d.time=now;d.last=along;
  }
  d.travel=along;
  if(d.kind==='page') {
    let p=d.offset-along/slide.width;
    if(d.interrupted&&p*d.interrupted<0)p=0;
    drawSlide(slide,slide.count<2 ? .13*Math.tanh(p*2):p);
  } else if(!reduced()&&d.kind==='sheet') {
    const y=along<0?-10*Math.tanh(-along/100):along;
    d.node.style.transform='translate3d(0,'+y+'px,0)';
    modal.style.backgroundColor='rgba(13,7,38,'+(.41*clamp(1-y/d.size,0,1))+')';
  } else if(!reduced()) {
    const edge=(group===0&&along>0)||(group===groups().length-1&&along<0);
    const shift=(edge?18:92)*Math.tanh(along/155);
    const lean=model.motionStyle==='cards'?' rotate('+(shift/25)+'deg) scale('+(1-Math.abs(shift)/2000)+')':
      model.motionStyle==='cube'?' perspective(900px) rotateY('+(shift/4)+'deg)':'';
    d.node.style.transform='translate3d('+shift+'px,0,0)'+lean;
    d.node.style.opacity=String(1-Math.abs(shift)/205);
  }
}
function endGesture(e,cancel=false) {
  const d=drag;
  if(!d||(e&&e.pointerId!==d.id))return;
  drag=null;
  root.removeAttribute('data-drag');
  if(!d.locked){
    if(d.interrupted&&slide){blockClickUntil=performance.now()+250;settle(slide,!cancel&&!!slide.goal);}
    flushState();return;
  }
  blockClickUntil=performance.now()+340;
  const v=performance.now()-d.time<85?d.v:0;
  const delta=d.travel||0;
  const flick=Math.abs(v)>.46&&Math.abs(delta)>12&&v*delta>0;
  if(d.kind==='page') {
    const s=slide;
    if(!s)return;
    const reverse=s.progress*v>.38;
    const commit=!cancel&&!reverse&&(Math.abs(s.progress)>.23||flick&&s.progress*delta<0);
    settle(s,commit,v);
  } else {
    const start=d.node.style.transform||'none',opacity=d.node.style.opacity||'1';
    const close=!cancel&&delta>0&&(delta>Math.min(d.size*.23,126)||flick);
    modal.style.removeProperty('background-color');
    d.node.style.removeProperty('transform');d.node.style.removeProperty('opacity');
    if(d.kind==='sheet'&&close)closeSheet(start);
    else if(d.kind==='group'&&!cancel&&(Math.abs(delta)>d.size*.2||flick)&&
      group-Math.sign(delta)>=0&&group-Math.sign(delta)<groups().length)changeGroup(group-Math.sign(delta));
    else animate(d.node,[{transform:start,opacity},{transform:'none',opacity:1}],220);
    flushState();
  }
}
root.addEventListener('pointerdown',startGesture);
window.addEventListener('pointermove',moveGesture,{passive:true});
window.addEventListener('pointerup',e=>endGesture(e));
window.addEventListener('pointercancel',e=>endGesture(e,true));
// The first Android 7 WebView predates Pointer Events. Share the same swipe logic.
if(!window.PointerEvent){
  const finger = touch => ({pointerId:touch.identifier,button:0,isPrimary:true,
    target:touch.target,clientX:touch.clientX,clientY:touch.clientY});
  root.addEventListener('touchstart',e=>{
    if(e.touches.length===1)startGesture(finger(e.touches[0]));
    else endGesture(null,true);
  },{passive:true});
  window.addEventListener('touchmove',e=>{
    if(drag && e.touches.length===1)moveGesture(finger(e.touches[0]));
    if(drag && drag.locked && e.cancelable)e.preventDefault();
  },{passive:false});
  window.addEventListener('touchend',e=>endGesture(finger(e.changedTouches[0])));
  window.addEventListener('touchcancel',()=>endGesture(null,true));
}
window.addEventListener('blur',()=>endGesture(null,true));
root.addEventListener('dragstart',e=>{if(e.target.closest('button'))e.preventDefault();});
root.addEventListener('click',e=>{
  if(e.detail&&performance.now()<blockClickUntil){e.preventDefault();e.stopImmediatePropagation();}
},true);
window.addEventListener('resize',()=>{
  resetMovement();
  if(ready()&&dock()&&tab==='home')paint(true);
  if(dialog&&dialog!=='languages')view.inert=true;
  flushState();
});
})();
