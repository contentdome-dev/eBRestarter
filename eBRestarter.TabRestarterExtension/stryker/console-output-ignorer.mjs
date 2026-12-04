/**
 * Stryker ignorer plugin: no mutants in console.* statements and in blocks that only contain such
 * statements. The output is diagnostic only and the tests do not check it, so these mutants would
 * always survive.
 */

const REASON = 'Console output is diagnostic only; the tests do not check log messages.';

function isConsoleCall(node) {
    const callee = node.type === 'ExpressionStatement' && node.expression.type === 'CallExpression' ? node.expression.callee : undefined;
    return callee?.type === 'MemberExpression' && callee.object.type === 'Identifier' && callee.object.name === 'console';
}

function isConsoleOnlyBlock(node) {
    return node.type === 'BlockStatement' && node.body.length > 0 && node.body.every(isConsoleCall);
}

export const strykerPlugins = [
    {
        kind: 'Ignore',
        name: 'console-output',
        value: {
            shouldIgnore(path) {
                return isConsoleCall(path.node) || isConsoleOnlyBlock(path.node) ? REASON : undefined;
            },
        },
    },
];
