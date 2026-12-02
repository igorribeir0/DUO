export const categories = ["Todas", "Esportes", "Dados", "Simulação"];
export const products = Object.freeze([
 {id:"sport",name:"Estatísticas Esportivas",category:"Esportes",icon:"⚽",featured:true,description:"Explore estatísticas esportivas, desempenho de equipes e dados de partidas.",features:["Estatísticas de equipes","Organização de dados de partidas","Sem dicas ou recomendações de apostas"]},
 {id:"market",name:"Análise de Dados",category:"Dados",icon:"⌁",description:"Visualize indicadores e organize informações para estudar mercados e séries históricas.",features:["Visualização de séries históricas","Indicadores e contexto educacional","Sem recomendações de compra ou venda"]},
 {id:"probability",name:"Laboratório de Probabilidades",category:"Simulação",icon:"◇",description:"Aprenda conceitos de aleatoriedade e probabilidade com experimentos matemáticos.",features:["Simulações de eventos aleatórios","Conceitos de probabilidade","Sem previsão de resultados de jogos"]}
]);
const normalize = v => String(v??"").normalize("NFD").replace(/[\u0300-\u036f]/g,"").toLowerCase().trim();
export function filterProducts(category="Todas",query=""){const q=normalize(query);return products.filter(p=>(category==="Todas"||p.category===category)&&normalize([p.name,p.category,p.description,...p.features].join(" ")).includes(q));}
