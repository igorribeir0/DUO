import {categories,products,filterProducts} from "/catalog.mjs";
const root=document.querySelector("#products"),filters=document.querySelector("#filters"),search=document.querySelector("#search"),dialog=document.querySelector("#detail");
let selected="Todas";
function el(tag,className,text){const n=document.createElement(tag);if(className)n.className=className;if(text!==undefined)n.textContent=text;return n;}
function render(){root.replaceChildren();const results=filterProducts(selected,search.value);document.querySelector("#results-count").textContent=results.length===1?"1 ferramenta encontrada":results.length+" ferramentas encontradas";document.querySelector("#reset-filter").hidden=selected==="Todas"&&!search.value;for(const p of results){const card=el("article",p.featured?"sport-featured":""),top=el("div","product-top"),icon=el("span","symbol",p.icon);icon.setAttribute("aria-hidden","true");top.append(icon,el("span","category",p.featured?"DESTAQUE · "+p.category:p.category));const btn=el("button","product-action","Conhecer ferramenta");btn.type="button";btn.append(el("span","","↗"));btn.setAttribute("aria-label","Conhecer "+p.name);btn.addEventListener("click",()=>show(p.id));card.append(top,el("h3","",p.name),el("p","",p.description),btn);root.append(card);}if(!results.length)root.append(el("p","empty","Nenhuma ferramenta encontrada. Tente outro termo."));for(const b of filters.querySelectorAll("button"))b.setAttribute("aria-pressed",String(b.dataset.category===selected));}
function show(id){const p=products.find(x=>x.id===id);if(!p)return;document.querySelector("#detail-title").textContent=p.name;document.querySelector("#detail-desc").textContent=p.description;document.querySelector("#detail-list").replaceChildren(...p.features.map(s=>el("li","",s)));dialog.showModal();}
for(const c of categories){const b=el("button","filter",c);b.type="button";b.dataset.category=c;b.addEventListener("click",()=>{selected=c;render()});filters.append(b);}
search.addEventListener("input",render);
document.querySelector("#reset-filter").addEventListener("click",()=>{selected="Todas";search.value="";render();search.focus();});
dialog.addEventListener("click",e=>{if(e.target===dialog){const rect=dialog.getBoundingClientRect();if(e.clientX<rect.left||e.clientX>rect.right||e.clientY<rect.top||e.clientY>rect.bottom)dialog.close();}});
render();

for(const button of dialog.querySelectorAll("[data-close-dialog]"))button.addEventListener("click",()=>dialog.close());
// Retire only the old DUO root worker after this storefront replaces the same domain.
if("serviceWorker" in navigator){navigator.serviceWorker.getRegistrations().then(regs=>Promise.all(regs.filter(reg=>[reg.active,reg.waiting,reg.installing].some(w=>w&&new URL(w.scriptURL).pathname==="/duo-sw.js")).map(reg=>reg.unregister()))).catch(()=>{});}

document.querySelector("#sports-link").addEventListener("click",()=>{selected="Esportes";search.value="";render();});

// Responsive navigation with keyboard support; desktop links stay visible.
const menuToggle=document.querySelector("#menu-toggle");
const nav=document.querySelector("#main-nav");
const narrow=window.matchMedia("(max-width: 900px)");
function setMenu(open){menuToggle.setAttribute("aria-expanded",String(open));nav.classList.toggle("is-open",open);}
function syncMenu(){menuToggle.hidden=!narrow.matches;setMenu(false);}
menuToggle.addEventListener("click",()=>setMenu(menuToggle.getAttribute("aria-expanded")!=="true"));
nav.querySelectorAll("a").forEach(link=>link.addEventListener("click",()=>setMenu(false)));
document.addEventListener("keydown",event=>{if(event.key==="Escape"&&menuToggle.getAttribute("aria-expanded")==="true"){setMenu(false);menuToggle.focus();}});
narrow.addEventListener("change",syncMenu);syncMenu();

// Educational match viewer: static fictional data, no forecasts.
const examples={a:{home:"Equipe A",away:"Equipe B",score:"2 × 1",rows:[["Posse de bola","58%","42%"],["Finalizações","12","8"],["Finalizações no alvo","5","3"],["Escanteios","6","4"],["Faltas","11","14"]]},b:{home:"Equipe C",away:"Equipe D",score:"0 × 0",rows:[["Posse de bola","47%","53%"],["Finalizações","9","10"],["Finalizações no alvo","3","2"],["Escanteios","4","5"],["Faltas","13","9"]]}};
const demoMatch=document.querySelector("#demo-match");
function renderDemo(){const d=examples[demoMatch.value]||examples.a;document.querySelector("#demo-score").replaceChildren(el("span","demo-team",d.home),el("strong","demo-result",d.score),el("span","demo-team",d.away));document.querySelector("#demo-home").textContent=d.home;document.querySelector("#demo-away").textContent=d.away;document.querySelector("#demo-stats").replaceChildren(...d.rows.map(([name,a,b])=>{const tr=el("tr"),th=el("th","",name);th.scope="row";tr.append(el("td","",a),th,el("td","",b));return tr;}));}
demoMatch.addEventListener("change",renderDemo);renderDemo();
