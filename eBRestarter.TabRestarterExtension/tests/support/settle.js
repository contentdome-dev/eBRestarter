'use strict';

/**
 * Resolves after every pending promise reaction has run. The fakes answer through promises only,
 * so one turn of the event loop lets all work that the extension started finish.
 * @returns {Promise<void>}
 */
function settle() {
    return new Promise((resolve) => setImmediate(resolve));
}

module.exports = { settle };
