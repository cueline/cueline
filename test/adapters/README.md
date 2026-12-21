# Adapter tests

One project per adapter package, each with a single story. They exist to answer one question
that a compiler cannot: **does this framework find and run a test method it inherited from another
assembly?**

It is not a hypothetical. NUnit does not — not without `[TestFixture]` repeated on the story — and
that was discovered by a story that simply never ran, silently, with the suite reporting success.
MSTest has the same rule for `[TestClass]`. xUnit has neither.

Each story therefore asserts something only a played story can know: that the browser opened and
navigated. A framework that quietly skips the inherited test fails these by finding no tests at all.

`selenium-xunit`, `selenium-nunit` and `selenium-mstest` ask the same of the Selenium adapters; they share
`SeleniumProof.cs`, the Selenium side of `Proof.cs`, and need a Chromium browser.

`desktop-xunit`, `desktop-nunit` and `desktop-mstest` ask the same of the desktop adapters. Each story
opens the window built in `desktop-window` — a form with a title and nothing else — and checks that
Windows reports that title. They run on Windows only, where there is a desktop to open.
