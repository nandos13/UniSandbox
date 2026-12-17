---
version: "0.1.2"
level: copilot
processes:
  design: pair
  implementation: copilot
  testing: pair
  documentation: copilot
  review: assist
---

This format is based on [AI-DECLARATION.md](https://ai-declaration.md/en/0.1.2).

## Notes

- UniSandbox was built with Claude Code, using Anthropic's Claude Opus 5.5 model.
- The maintainer set the goals and scope, and made the design decisions. Claude researched the
  options, ran experiments against installed Unity editors, and recommended a choice; the maintainer
  accepted, changed or rejected each one.
- Claude wrote the code, the tests and the documentation, one roadmap step at a time, starting each
  step only at the maintainer's request.
- The maintainer reviewed every change and committed it by hand; Claude made no commits. Claude also
  reviewed the documentation at the maintainer's request.
