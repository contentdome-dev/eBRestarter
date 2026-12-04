'use strict';

class FakeEventTarget {
    #listeners = new Map();

    addEventListener(type, listener) {
        this.#listeners.set(type, [...(this.#listeners.get(type) ?? []), listener]);
    }

    /** Calls the listeners of the event synchronously, as the browser does for user input. */
    emit(type) {
        const event = { type, target: this };
        for (const listener of this.#listeners.get(type) ?? []) {
            listener(event);
        }
    }
}

/**
 * The parts of an HTML element that the popup and the options script use. innerHTML and textContent
 * share one content, and value and checked convert what is assigned, as in the DOM.
 */
class FakeElement extends FakeEventTarget {
    #content = '';
    #value = '';
    #checked = false;

    constructor(tagName, attributes = {}) {
        super();
        this.tagName = tagName.toUpperCase();
        this.id = attributes.id ?? '';
        this.type = attributes.type ?? '';
        this.className = attributes.class ?? '';
        this.dataset = attributes['data-i18n'] === undefined ? {} : { i18n: attributes['data-i18n'] };
        this.style = parseInlineStyle(attributes.style ?? '');
        this.#value = attributes.value ?? '';
    }

    get innerHTML() {
        return this.#content;
    }

    set innerHTML(html) {
        this.#content = String(html);
    }

    get textContent() {
        return this.#content.replaceAll(/<[^>]*>/g, '');
    }

    set textContent(text) {
        this.#content = String(text);
    }

    get value() {
        return this.#value;
    }

    set value(value) {
        this.#value = String(value);
    }

    get checked() {
        return this.#checked;
    }

    set checked(checked) {
        this.#checked = Boolean(checked);
    }

    click() {
        this.emit('click');
    }
}

class FakeDocument extends FakeEventTarget {
    #elements;

    constructor(elements) {
        super();
        this.#elements = elements;
    }

    append(element) {
        this.#elements.push(element);
    }

    getElementById(id) {
        return this.#elements.find((element) => element.id === id) ?? null;
    }

    querySelectorAll(selector) {
        if (selector !== '[data-i18n]') {
            throw new SyntaxError(`The fake document does not support the selector "${selector}".`);
        }
        return this.#elements.filter((element) => element.dataset.i18n !== undefined);
    }
}

function parseInlineStyle(style) {
    const declarations = style.split(';').map((declaration) => declaration.split(':').map((part) => part.trim()));
    return Object.fromEntries(declarations
        .filter(([property, value]) => property && value)
        .map(([property, value]) => [property.replaceAll(/-([a-z])/g, (_, letter) => letter.toUpperCase()), value]));
}

/**
 * Builds a document from the elements of an HTML page that have an id or a data-i18n attribute,
 * which are the only ones the scripts look up.
 * @param {string} html
 */
function createDocumentFromHtml(html) {
    const elements = [];
    for (const [, tagName, attributeText] of html.matchAll(/<([a-z][a-z0-9]*)\b([^>]*)>/gi)) {
        const attributes = Object.fromEntries(Array.from(attributeText.matchAll(/([\w-]+)="([^"]*)"/g), ([, name, value]) => [name, value]));
        if (attributes.id !== undefined || attributes['data-i18n'] !== undefined) {
            elements.push(new FakeElement(tagName, attributes));
        }
    }
    return new FakeDocument(elements);
}

/**
 * Builds a document from element descriptions, for scripts without an HTML page.
 * @param {{ tagName: string, [attribute: string]: string }[]} descriptions
 */
function createDocument(descriptions) {
    return new FakeDocument(descriptions.map(({ tagName, ...attributes }) => new FakeElement(tagName, attributes)));
}

module.exports = { createDocument, createDocumentFromHtml, FakeElement };
