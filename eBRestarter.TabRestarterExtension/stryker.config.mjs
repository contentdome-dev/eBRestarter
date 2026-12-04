// Mutation testing of the extension scripts with StrykerJS: npm run test:mutation
/** @type {import('@stryker-mutator/api/core').PartialStrykerOptions} */
export default {
    mutate: ['TabRestarterExtension/**/*.js'],

    // The tests use the built-in node:test runner, for which StrykerJS has no runner plugin. The command
    // runner starts the tests once per mutant and names the mutant in __STRYKER_ACTIVE_MUTANT__;
    // tests/support/extension-sandbox.js passes it into the V8 context of the script.
    testRunner: 'command',
    commandRunner: {
        command: 'node --test --test-isolation=none --test-timeout=2000 --test-reporter=dot "tests/**/*.test.js"',
    },
    coverageAnalysis: 'off',
    concurrency: 4,

    appendPlugins: ['./stryker/console-output-ignorer.mjs'],
    ignorers: ['console-output'],

    reporters: ['progress', 'clear-text', 'html', 'json'],
    htmlReporter: { fileName: 'TestResults/mutation/mutation-report.html' },
    jsonReporter: { fileName: 'TestResults/mutation/mutation-report.json' },
    thresholds: { high: 80, low: 60, break: 0 },

    // Git ignores TestResults, bin and obj in this repository.
    tempDirName: 'TestResults/stryker-tmp',
    incrementalFile: 'TestResults/mutation/stryker-incremental.json',
    ignorePatterns: ['/TestResults', '/bin', '/obj'],
};
