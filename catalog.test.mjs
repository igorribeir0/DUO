import test from 'node:test';import assert from 'node:assert/strict';import {products,filterProducts,categories} from './public/catalog.mjs';
test('catalog contains two unique educational products',()=>{assert.equal(products.length,2);assert.equal(new Set(products.map(p=>p.id)).size,products.length);assert.ok(products.every(p=>categories.includes(p.category)));});
test('filter by category',()=>assert.deepEqual(filterProducts('Dados').map(p=>p.id),['market']));
test('search ignores accents and case',()=>assert.ok(filterProducts('Todas','PROBABILIDADE').some(p=>p.id==='probability')));
test('combined filters',()=>assert.equal(filterProducts('Simulação','mercados').length,0));
test('blank and unknown queries',()=>{assert.equal(filterProducts('Todas','  ').length,2);assert.equal(filterProducts('Todas','xyz123').length,0);});

test('product display names are Portuguese',()=>{assert.deepEqual(products.map(p=>p.name),['Análise de Dados','Laboratório de Probabilidades']);});

