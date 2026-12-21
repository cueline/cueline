"""A test command in another language, for the conformance suite: it plays a frozen case back through
the language-neutral path of `cueline render`.

It stands where `npx playwright test` or `pytest` would stand in a project with no .NET in it. Asked to
describe a story, it writes the case's steps.json; asked to record it, the case's timeline.json for the
language being filmed. The suite then cuts what it wrote and requires the very bytes the .NET path cut
(test/conformance/cases/*/expected).

It is strict about what it is told, because what it is told is the contract: every run names the story,
the project and both folders, exactly one kind of run, and CUELINE_OUT is CUELINE_WORK or the language's
folder under it. Anything else is an exit code of 3, and the suite fails.

FIXTURE_CASE (from "test.env" in cueline.json) names the frozen case to play back.
"""

import os
import shutil
import sys


def fail(message):
    print("replay.py: " + message, file=sys.stderr)
    sys.exit(3)


def flag(name):
    value = os.environ.get(name, "")
    return value not in ("", "0") and value.lower() != "false"


def main():
    case = os.environ.get("FIXTURE_CASE") or fail("FIXTURE_CASE is not set")
    story = os.environ.get("CUELINE_STORY") or fail("CUELINE_STORY is not set")
    work = os.environ.get("CUELINE_WORK") or fail("CUELINE_WORK is not set")
    out = os.environ.get("CUELINE_OUT") or fail("CUELINE_OUT is not set")
    project = os.environ.get("CUELINE_PROJECT") or fail("CUELINE_PROJECT is not set")
    language = os.environ.get("CUELINE_LANG")

    for folder in (work, out, project):
        if not os.path.isabs(folder) or not os.path.isdir(folder):
            fail(f"'{folder}' is not an absolute path to a folder that exists")

    if not os.path.isfile(os.path.join(project, "cueline.json")):
        fail("CUELINE_PROJECT has no cueline.json")

    expected_out = os.path.join(work, language) if language else work
    if os.path.normcase(os.path.normpath(out)) != os.path.normcase(os.path.normpath(expected_out)):
        fail(f"CUELINE_OUT is '{out}', expected '{expected_out}'")

    kinds = [name for name in ("CUELINE_DESCRIBE", "CUELINE_MEASURE", "CUELINE_RECORD", "CUELINE_FRAMES", "CUELINE_LIST") if flag(name)]
    if len(kinds) != 1:
        fail(f"expected exactly one kind of run, got {kinds}")

    if os.path.basename(os.path.normpath(work)) != story:
        fail(f"CUELINE_WORK '{work}' is not the folder of '{story}'")

    if kinds == ["CUELINE_DESCRIBE"]:
        if language:
            fail("a describing run is never for one language")
        shutil.copyfile(os.path.join(case, "steps.json"), os.path.join(work, "steps.json"))
    elif kinds == ["CUELINE_RECORD"]:
        source = os.path.join(case, language, "timeline.json") if language else os.path.join(case, "timeline.json")
        shutil.copyfile(source, os.path.join(out, "timeline.json"))
    else:
        fail(f"{kinds[0]} is not asked of this fixture")

    return 0


if __name__ == "__main__":
    sys.exit(main())
