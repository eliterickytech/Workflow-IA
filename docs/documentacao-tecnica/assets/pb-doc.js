"use strict";
const normalize = (value) => value.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();
function setupClassFilter() {
    const input = document.querySelector('#class-filter');
    const output = document.querySelector('#class-filter-count');
    if (!input)
        return;
    const cards = Array.from(document.querySelectorAll('.cls'));
    const groups = Array.from(document.querySelectorAll('.cls-group'));
    const haystack = new Map();
    for (const card of cards)
        haystack.set(card, normalize(card.textContent ?? ''));
    const apply = () => {
        const terms = normalize(input.value).split(/\s+/).filter((term) => term.length > 0);
        let visible = 0;
        for (const card of cards) {
            const text = haystack.get(card) ?? '';
            const match = terms.every((term) => text.includes(term));
            card.hidden = !match;
            if (match)
                visible += 1;
        }
        for (const group of groups) {
            group.hidden = group.querySelector('.cls:not([hidden])') === null;
        }
        if (output)
            output.value = `${visible} de ${cards.length} tipos`;
    };
    input.addEventListener('input', apply);
    apply();
}
function collapseMenuOnNarrowScreens() {
    const menu = document.querySelector('.pb-menu details');
    if (menu && window.matchMedia('(max-width: 900px)').matches)
        menu.open = false;
}
setupClassFilter();
collapseMenuOnNarrowScreens();
