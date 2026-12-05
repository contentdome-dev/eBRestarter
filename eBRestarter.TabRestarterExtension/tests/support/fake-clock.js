'use strict';

const { settle } = require('./settle');

/**
 * Replaces setTimeout and clearTimeout for an extension script. Time only moves when a test calls
 * tick(), so the tests never wait for real time.
 */
class FakeClock {
    #now = 0;
    #nextTimerId = 1;
    #timers = new Map();

    setTimeout = (callback, delay = 0, ...args) => {
        const timerId = this.#nextTimerId++;
        this.#timers.set(timerId, { dueAt: this.#now + Math.max(0, Number(delay) || 0), callback, args });
        return timerId;
    };

    clearTimeout = (timerId) => {
        this.#timers.delete(timerId);
    };

    /** Milliseconds since the clock was created. */
    get now() {
        return this.#now;
    }

    /** Number of timers that have neither run nor been cleared. */
    get pendingTimers() {
        return this.#timers.size;
    }

    /**
     * Lets the pending work settle, then moves the time forward and runs the timers that fall due,
     * earliest first. The work that a timer starts settles before the next timer runs, as in the browser.
     * @param {number} milliseconds
     */
    async tick(milliseconds) {
        await settle();
        const target = this.#now + milliseconds;
        for (let due = this.#nextDueTimer(target); due; due = this.#nextDueTimer(target)) {
            const [timerId, timer] = due;
            this.#timers.delete(timerId);
            this.#now = timer.dueAt;
            timer.callback(...timer.args);
            await settle();
        }
        this.#now = target;
    }

    #nextDueTimer(target) {
        let next;
        for (const entry of this.#timers) {
            const [, timer] = entry;
            if (timer.dueAt <= target && (next === undefined || timer.dueAt < next[1].dueAt)) {
                next = entry;
            }
        }
        return next;
    }
}

module.exports = { FakeClock };
