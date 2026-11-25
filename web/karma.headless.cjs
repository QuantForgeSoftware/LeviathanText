'use strict';

const seed = process.env.LEVIATHANTEXT_JASMINE_SEED;
if (seed !== undefined && !/^[0-9]{1,12}$/.test(seed)) {
  throw new Error('LEVIATHANTEXT_JASMINE_SEED must contain 1 to 12 ASCII digits');
}

function JasmineSeedReporter() {
  this.onBrowserComplete = (_browser, result) => {
    if (result?.order) {
      console.log(`Jasmine random seed: ${result.order.seed}`);
    }
  };
}

module.exports = config => config.set({
  basePath: __dirname,
  hostname: '127.0.0.1',
  listenAddress: '127.0.0.1',
  port: 0,
  frameworks: ['jasmine'],
  plugins: [
    require('karma-jasmine'),
    require('karma-chrome-launcher'),
    require('karma-jasmine-html-reporter'),
    require('karma-coverage'),
    { 'reporter:jasmine-seed': ['type', JasmineSeedReporter] },
  ],
  client: { jasmine: { random: true, ...(seed === undefined ? {} : { seed }) } },
  reporters: ['progress', 'kjhtml', 'jasmine-seed'],
  jasmineHtmlReporter: { suppressAll: true },
  browsers: ['WorkspaceSuiteChromeHeadless'],
  customLaunchers: {
    WorkspaceSuiteChromeHeadless: {
      base: 'ChromeHeadless',
      // This generated suite can exceed Chrome's per-document history write limit.
      // Keep the flag in this launcher so ordinary and packaged Chrome retain the default.
      flags: ['--disable-ipc-flooding-protection', '--remote-debugging-port=0',
        '--disable-background-networking', '--disable-sync', '--disable-component-update',
        '--host-resolver-rules=MAP * ~NOTFOUND, EXCLUDE 127.0.0.1',
        '--proxy-server=http://127.0.0.1:1', '--proxy-bypass-list=127.0.0.1'],
    },
  },
});
