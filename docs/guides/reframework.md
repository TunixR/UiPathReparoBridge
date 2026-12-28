# REFramework

In a REFramework project, Reparo's blocks go in `Framework/Process.xaml`, the file that does the work of one
Transaction. Each time REFramework invokes it is a run of its own. Reparo repairs the screen while the run is still
open, and REFramework's own handling comes after it.

Leave the rest of the template as you would without Reparo: `Main.xaml`, its retries, `SetTransactionStatus.xaml` and
the other files need no change for it.

## Set it up

1. Write your steps in `Process.xaml` first. The template's own has none, so there is nothing yet to put blocks around.
2. Add the blocks, by hand or with a [retrofit](retrofitting.md). A retrofit takes only `Process.xaml`.
3. Name Reparo Process for what one Transaction does, such as "Approve a spending request". The retrofit leaves
   REFramework's own name, "Process", which tells Reparo nothing.
4. Set its [CaseId](#case-id).
5. Give Reparo the [transaction fields](#transaction-fields) it needs.

A `Process.xaml` that approves one request may then look like this:

```
Reparo Process "Approve a spending request"   CaseId: in_TransactionItem.Reference
                                              Variables: request, amount
  Use Application/Browser 'Spending'
    Reparo Activity "Review the request"
      Reparo Task "Open the request"
        Click 'Open request'
      Reparo Task "Read the amount"
        Get Text 'Amount'
    Reparo If "Above the limit?"              Condition: amount > 500
      Then:
        Reparo Activity "Refuse the request"
          Reparo Task "Leave it to a person"
            Throw BusinessRuleException
      Else:
        Reparo Activity "Approve the request"
          Reparo Task "Confirm the approval"
            Click 'Approve'
```

If `Process.xaml` only invokes other files, the retrofit refuses it, because it has no UiPath UI activity of its own
([RP-RET-006](messages.md#rp-ret-006)). Add the blocks by hand, with a
[Reparo Subprocess](building-a-process.md#other-workflow-files) for each file, or name those files in the command to
give each its own Reparo Process.

## What happens to a Transaction

| In `Process.xaml` | Reparo | The Transaction ends |
| --- | --- | --- |
| Nothing fails | Isn't asked | Successful |
| A UI failure, and Reparo repairs it | The run goes on, and Reparo learns that it succeeded | Successful |
| A UI failure, and Reparo can't repair it | REFramework gets the original exception | System exception: REFramework closes the applications, opens them again and retries, as it did without Reparo |
| A `BusinessRuleException` | Never gets it | Business exception |
| A `BusinessRuleException` after a repair | Learns that the run didn't succeed, because a bad repair can cause one | Business exception |

Reparo's repair comes before REFramework's retry: once REFramework has the exception, it closes the applications, and
nothing is left to repair.

After a repair that failed, REFramework's "System exception" log line and the queue item's failure Reason name the
Reparo Task as the source, not the UiPath activity that failed. The rest of both is the same as without Reparo.

## Retries

Reparo repairs one failure per run, and each retry is a new run. So a Transaction that keeps failing may go to Reparo
once per attempt: `MaxRetryNumber` + 1 times, or with an Orchestrator queue once more than its Max # of retries.

With a queue, you can keep Reparo to the first attempt. Set **Recoverable** on each Reparo Activity in `Process.xaml` to
`in_TransactionItem.RetryNo = 0`. See [Recoverable](failures.md#keeping-a-failure-from-reparo-recoverable).

## Case id

By default the case id is the job's Key, which all the job's Transactions share. Set Reparo Process's **CaseId** to
something that names the Transaction:

- With a queue, `in_TransactionItem.Reference`, when the items have one. Otherwise `in_TransactionItem.ItemKey.ToString`.
  Orchestrator's retry of an item keeps its reference and gets a new key.
- With other data, the field that identifies it, such as an invoice number.

## Transaction fields

Reparo never gets an argument, so it sees neither `in_TransactionItem` nor `in_Config`. To show it a field, declare a
Variable on Reparo Process that starts with it:

| Name | Type | Default |
| --- | --- | --- |
| `invoiceId` | String | `in_TransactionItem.SpecificContent("InvoiceId").ToString` |

Reparo gets every Variable on Reparo Process, so leave out what it mustn't have. See
[Variables](building-a-process.md#variables).

## Without a queue

The template is made for an Orchestrator queue. For other data, change `TransactionItem`'s type in `Main.xaml`, and the
matching argument in `GetTransactionData.xaml` and `Process.xaml`. Leave `SetTransactionStatus.xaml` as it is, and have
`Main.xaml` pass it `Nothing` as the item: it needs a queue item, and doesn't compile with another type. Do this before
the retrofit or after it: Reparo doesn't need it, REFramework does.

## Other files

A failure in a file that REFramework itself invokes, such as a login in `InitAllApplications.xaml`, goes to REFramework
and never to Reparo. To have Reparo repair it too, give that file a Reparo Process of its own, with its own name. With
`reparo-retrofit`, name the file in the command.

A file that `Process.xaml` invokes from a Reparo Subprocess is part of the run, and Reparo gets its UI failures. See
[Other workflow files](building-a-process.md#other-workflow-files).
