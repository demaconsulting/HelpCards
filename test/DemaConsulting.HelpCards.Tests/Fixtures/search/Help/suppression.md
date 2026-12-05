---
title: Suppression comments
summary: HTML comments that switch rules off for a part of a file.
aliases:
  - suppress
  - lintmark-disable
  - markdownlint-disable
tags:
  - reference
---
A suppression comment is an HTML comment that switches rules off for a part of one file. For a whole project, use
the `rules` setting instead.

- `<!-- lintmark-disable RULES -->`: from here to the matching `enable`.
- `<!-- markdownlint-disable MD004 -->`: the same, in the markdownlint family.

Rules are named by identifier or number. The suppressed passages report nothing.
