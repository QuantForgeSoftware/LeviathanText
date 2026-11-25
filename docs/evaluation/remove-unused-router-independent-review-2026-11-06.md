# Unused-router candidate independent review — November 6

## Source and bundle result

The isolated PERF-UI-01 candidate removes an unused Angular Router import/outlet and `provideRouter([])` setup from App/AppConfig. The route list is empty and current production source has no Router, ActivatedRoute, routerLink or RouterOutlet consumer outside those three setup references; native collection navigation uses ProjectsPage URLSearchParams/history.replaceState. App, ProjectsPage and every workspace remain eagerly mounted. No deferred import, loading/error/reload state, auth/coordinator/credential/geometry logic or dependency version changes. This is simpler than the separately retained deferred-collections alternative. Future actual route requirements would need an explicit design change; none are inferred today.

Independent direct browserentrypoint/static-import traversal measures initial517251Bbaseline versus441306Bcandidate: **75945B reduction**, unchanged500000Binitial gate passes. Total actual emitted browserfiles do not increase. Registered sourcepins stillmatch both trees, and compiledassets in root's instrumented diagnostic servedcopies are byte-identical to those builds. Only identical observer instrumentation is added to servedindexcopies; it is not a production change. Exact sizes/hashes are retained in `independent-sizes-v1.json`. Buildbyte reduction is not a startup-speed guarantee.

## Independent generated behavior controls

New candidate-only `app-native-history.spec.ts` uses the real AppConfig, ProjectsPage, HTTPclient/authinterceptor and workspace coordinator. Unrelated shellpanels and SurfaceView are replaced only in this fixture; the latter is an explicitly declared mounted-state probe, not a real editor-geometry substitute. The same6 controls pass against both baseline and candidate. The fullcandidate suite passes **686/686** (original680 plus6new), with no skips/fitting/model/provider calls.

Controls verify: authorized project/surface/line query restores via native replaceState with no new historyentry; freshidentity403 neverfetchesprivateproject/list and doesnottrustqueryintent; absentproject cannotbeopenedbyguessingURL; missingline doesnotmountaguessedcapture; mountedselection/localdraft-probe state remains throughaccountboundary and unsavednavigationblock; currentcredentials dispatchasheaderswithoutleakingintohistoryURLs. Existing680 controls retain real component geometry/authorization/editorcoverage; no new realeditor-recovery claim comes from the probe.

All production files remain unchanged by this reviewer. The new regression is isolated under both candidate/baseline testtrees and excluded from production compilation. Scoped generated controlregistration/sourcepins and full/focused logs are retained under `.artifacts/experiments/remove-unused-router-v1/`.

## Actual API/browser performance gate

Root owns actual CUA/browser collection and disposable pairedAPIhosts. Review of prospective browser-registration-v1.json and observer/hostsource confirms the same observer, compiledassetpins, actualsameorigin firstDOM-readycollectionmetric, two new generated local profiles and a fixedwarmmedian tolerance of baseline+20ms. This metric observes a visible, nonhidden collectionbutton after currentme/list processing; it is not compositorpaint, generalnetworklatency or a sharedserver deployment qualification. Coldvisits are descriptive; the preregistered12warmvisits use counterbalanced ABBA order.

The root-observed14actualbrowserrecords match the preregistered2cold+12warmABBA order. Independently recomputed warmmedians are69.1499999165535msbaseline and73.14999997615814mscandidate: candidate+4.000000059604645ms, within the fixed+20ms gate. This is a small observed warmmedian increase within tolerance, not a speedimprovement claim. Cold317.5msbaseline/139.80000007152557mscandidate remain descriptiveonly. Both colddecoded JS byte totals match the exact compiledasset sizes; everyvisit lists the expectedtwo JSresources and one visiblecollectionbutton, with no unexpectedcodechunk. Warmzero decodedsize is cached-resource reporting, not absenceofexecution.

The paired generated localAPIproject selections and fullpagereloads retain exactly each admittedprofile's ownprojectquery and readyheading, with no observedconsolewarnings/errors. These are localanonymous-profile browserflows, not broadshared-account/geometry/platformqualification. The generatedrealHTTP/accountboundary tests supply separate negativecredential/owner evidence. The same APIbinary hash is recorded for bothprofiles. BothownedserverPIDs in admission match clean exit0 receipts, and root reports the ownedCUAtabclosed. Reviewer didnotrerun browseractions; it independently verifies the operator-observed record bindings, exact order, arithmetic, servedasset/sourceclosure and cleanup.

## Recommendation

**Approve bounded adoption of the exact three-file unused-router removal plus the six new regressioncontrols.** Registeredsize, no-newchunk, localDOM-readiness tolerance, nativehistory/deep-link and authorization/lifecycle regression gates pass. Root must copy the exact reviewed App.ts/App.html/App.config.ts candidate bytes and the new spec, then perform the integrated productionbuild/full686frontend gate and source-delta closure. Do not adopt the deferredalternative, increasebudgets, claim generalstartupspeed, or infer newroute/sharedserver/editorgeometry capability. Existing scholarly, imaging and deployment gates remain separate.

Machine bindings and exact finalpins are retained in `.artifacts/experiments/remove-unused-router-v1/independent-verification-v1.json`; no production file was changed by this reviewer.
