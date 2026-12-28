from dataclasses import dataclass

from fake_reparo import Act, DeferredPoint, FakeReparo
from screen import centre_of, monitor_size, process_of

WINDOW = "Spending requests"


@dataclass(frozen=True)
class Labelled(DeferredPoint):
    """The control in the spending app's window that shows `text`."""

    text: str


class SpendingReparo(FakeReparo):
    """Reads where things are off the spending app's window, as Reparo reads them off a screenshot."""

    app_process: int | None = None

    def screenshot_size(self) -> tuple[int, int]:
        return monitor_size()

    async def locate(self, target: DeferredPoint) -> list[float]:
        assert isinstance(target, Labelled)
        self.app_process = process_of(WINDOW)
        return list(centre_of(WINDOW, target.text))


def brings_back(action: str) -> list[Act]:
    return [
        Act("left_single", Labelled("Find an action")),
        Act("type", content=f"{action.lower()}\n"),
    ]


BRINGS_APPROVE_BACK = brings_back("Approve")
APPROVES_ITSELF = [*BRINGS_APPROVE_BACK, Act("left_single", Labelled("Approve"))]
