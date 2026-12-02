import test from 'node:test';import assert from 'node:assert/strict';import {products,filterProducts,categories} from './public/catalog.mjs';
test('catalog contains three unique demo products',()=>{assert.equal(products.length,3);assert.equal(new Set(products.map(p=>p.id)).size,3);assert.ok(products.every(p=>categories.includes(p.category)));});
test('filter by category',()=>assert.deepEqual(filterProducts('Dados').map(p=>p.id),['market']));
test('search ignores accents and case',()=>assert.ok(filterProducts('Todas','ESTATISTICAS').some(p=>p.id==='sport')));
test('combined filters',()=>assert.equal(filterProducts('Simulação','mercados').length,0));
test('blank and unknown queries',()=>{assert.equal(filterProducts('Todas','  ').length,3);assert.equal(filterProducts('Todas','xyz123').length,0);});

test('product display names are Portuguese',()=>{assert.deepEqual(products.map(p=>p.name),['Estatísticas Esportivas','Análise de Dados','Laboratório de Probabilidades']);});

test('sports content is first and separately filterable',()=>{assert.equal(products[0].id,'sport');assert.equal(products[0].featured,true);assert.deepEqual(filterProducts('Esportes').map(p=>p.id),['sport']);});
