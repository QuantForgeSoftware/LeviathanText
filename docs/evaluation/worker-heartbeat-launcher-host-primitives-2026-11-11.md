# Held heartbeat host primitives

Two bounded local checks ran with generated Python children. Neither loaded
the application Worker, ran a resource sampler, or measured heartbeat
overhead.

1. The exact captured driver reaper saw the direct child alive, then
   reaped its actual exit code 7 exactly once with `wait4(WNOHANG)`.
   A repeat used the retained result without another syscall. The
   tool exited 0 and an independent process check found no matching PID
   or process group.
2. The exact captured launcher and watchdog sources ran with one
   harmless self-expiring child per case. The ordinary ready/start/done
   and acknowledgement path exited 0. Loss of the owner control
   writer and a missing start frame at the local hard deadline each
   stopped the still-owned group; both launchers exited by signal 9.
   The child could read its private writer and could not access the
   launcher's two owner descriptors. The tool exited 0 and an
   independent process check found none of the six recorded PIDs or
   three groups.

Raw records are in
`.artifacts/experiments/worker-heartbeat-wait4-host-primitive-2026-11-11/`
and `.artifacts/experiments/worker-heartbeat-launcher-host-primitive-2026-11-11/`.
These checks establish only the exercised local primitives. They do not
qualify the full campaign, a real worker's stream and sampler custody,
or interruption during final evidence publication.
