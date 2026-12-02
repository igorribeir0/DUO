"use strict";
// Only enable products after legal review, verified terms, and an approved checkout.
// No secrets or customer information belong in this file.
const catalog = [
 {name:"Análise de dados",category:"Ferramentas",description:"Recursos educacionais para interpretar indicadores e visualizar informações.",active:false,checkout:null},
 {name:"Estatísticas esportivas",category:"Educação",description:"Organização de informações e estatísticas de partidas, sem recomendações de apostas.",active:false,checkout:null},
 {name:"Laboratório de probabilidades",category:"Simulação",description:"Simulações didáticas de eventos aleatórios, sem previsões de resultados futuros.",active:false,checkout:null}
];
function render(){const root=document.getElementById("products");for(const p of catalog){const card=document.createElement("article");const tag=document.createElement("span");tag.textContent=p.category;const title=document.createElement("h3");title.textContent=p.name;const desc=document.createElement("p");desc.textContent=p.description;const action=document.createElement("div");action.className="disabled";action.textContent="Em preparação";card.append(tag,title,desc,action);root.append(card)}}
render();
