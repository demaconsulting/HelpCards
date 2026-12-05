---
title: Link tests to requirements
summary: Name the tests that prove each requirement.
aliases:
  - link
  - tests-field
tags:
  - reference
---
A requirement is proven by tests. List their names in `tests:` inside the requirement, or in `mappings:` at the top
of any loaded file, for tests maintained apart from the requirements.

## How a name matches

A link matches when its parts equal the last parts of the qualified name of a result. Native C++ (CppUnitTest)
records `Ns::Class::Method`; copy it or a shorter ending.
