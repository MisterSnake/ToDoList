# client-task-management Specification

## Purpose

Gives signed-in users views to see, filter and page through their tasks, create and edit tasks, and delete them, on both mobile and desktop.

## Requirements

### Requirement: Task views require a session
The task list, create and edit pages SHALL be available only with an active session, following the existing rule that unauthenticated users are sent to login and returned to the requested page afterwards.

#### Scenario: Deep link to a task without a session
- **WHEN** a user without a session opens `/tasks/{id}`
- **THEN** they are redirected to the login page
- **AND** after logging in they are taken to `/tasks/{id}`

### Requirement: Navigation to tasks
A signed-in user SHALL be able to reach the task list from the toolbar on every page, including through the compact menu on narrow screens.

#### Scenario: Toolbar entry
- **WHEN** a signed-in user selects "Tasks" in the toolbar
- **THEN** the task list is shown

#### Scenario: Anonymous toolbar
- **WHEN** no user is signed in
- **THEN** the toolbar does not show "Tasks"

### Requirement: Task list view
The task list page SHALL show the user's tasks in the order the backend returns them, with each task's title, status and due date, and SHALL mark tasks that are not `Done` and whose due date is before the user's local today as overdue. It SHALL show a loading indicator while waiting and an empty state with a "New task" action when there are no tasks.

#### Scenario: Tasks shown
- **WHEN** a user with tasks opens the task list
- **THEN** each task's title, status and due date are shown in the backend's order

#### Scenario: Overdue task
- **WHEN** the list contains a `Todo` task whose due date is before the user's local today
- **THEN** that task is marked as overdue
- **AND** a `Done` task with a past due date is not marked as overdue

#### Scenario: Empty list
- **WHEN** a user with no tasks opens the task list
- **THEN** an empty state is shown with a "New task" action

#### Scenario: Loading
- **WHEN** the task list is waiting for the backend
- **THEN** a loading indicator is shown

#### Scenario: Backend error
- **WHEN** loading the task list fails with a non-validation error
- **THEN** the error is shown in the shared error display

### Requirement: Task list pagination
The task list SHALL request one page at a time from the backend, show the total number of tasks, and let the user move between pages and choose a page size of 10, 20 or 50, defaulting to 20. The current page, page size and status filter SHALL be kept in the URL so reloading or sharing the URL shows the same page.

#### Scenario: Next page
- **WHEN** a user with 25 tasks and page size 20 moves to the next page
- **THEN** the list requests page 2 from the backend and shows the remaining 5 tasks

#### Scenario: Change page size
- **WHEN** the user changes the page size to 50
- **THEN** the list requests page 1 with page size 50

#### Scenario: Reload keeps the page
- **WHEN** the user reloads the task list while on page 2 with the `Done` filter
- **THEN** page 2 of the `Done` tasks is shown

### Requirement: Task list status filter
The task list SHALL let the user show all tasks or only tasks with one status. Changing the filter SHALL request the first page of matching tasks from the backend.

#### Scenario: Filter by status
- **WHEN** the user selects the `InProgress` filter while on page 3
- **THEN** the list requests page 1 of `InProgress` tasks and shows only those

#### Scenario: Clear filter
- **WHEN** the user selects "All"
- **THEN** the list requests page 1 without a status filter

### Requirement: Task form
Creating and editing SHALL use the same form with title, description, status and due date. Status SHALL default to `Todo` when creating. The date picker SHALL not offer dates before the user's local today. The form SHALL check the backend's length and required rules before submitting, and SHALL show backend field errors next to the matching fields.

#### Scenario: Client-side validation
- **WHEN** the user submits with an empty title, a title over 200 characters, a description over 2000 characters, or no due date
- **THEN** the form shows a message next to each invalid field and sends no request

#### Scenario: Past dates not selectable
- **WHEN** the user opens the due date picker
- **THEN** dates before the user's local today cannot be selected

#### Scenario: Backend field errors
- **WHEN** the backend answers a save with 400 and field errors
- **THEN** each message is shown next to its matching field
- **AND** the entered values are kept

#### Scenario: Submitting state
- **WHEN** a save request is in progress
- **THEN** the submit button is disabled and a progress indicator is shown

### Requirement: Create a task from the UI
The user SHALL be able to open a "New task" form from the task list. A successful save SHALL return to the task list and confirm that the task was created. Cancelling SHALL return to the task list without saving.

#### Scenario: Task created
- **WHEN** the user fills in a valid form on the new task page and saves
- **THEN** the task is created in the backend
- **AND** the user is taken to the task list with a confirmation that the task was created

#### Scenario: Cancel
- **WHEN** the user cancels the new task form
- **THEN** no request is sent and the task list is shown

### Requirement: Edit a task from the UI
Selecting a task in the list SHALL open its edit page with the form filled from the backend. A successful save SHALL return to the task list and confirm the update. If the task does not exist or is not the user's, the page SHALL show a "Task not found" message with a way back to the list instead of the form.

#### Scenario: Open and save
- **WHEN** the user opens a task, changes its status to `Done` and saves
- **THEN** the task is updated in the backend
- **AND** the user is taken back to the task list with a confirmation

#### Scenario: Overdue task can be edited
- **WHEN** the user opens a task whose due date has passed and changes only its status
- **THEN** the form accepts the stored due date and the save succeeds

#### Scenario: Task not found
- **WHEN** the user opens `/tasks/{id}` and the backend answers 404
- **THEN** a "Task not found" message with a link to the task list is shown
- **AND** the error is not shown in the shared error display

### Requirement: Delete a task from the UI
The user SHALL be able to delete a task from the list and from its edit page, after confirming in a dialog that names the task. Cancelling the dialog SHALL send no request. After deletion, the list SHALL reload; if the current page becomes empty and is not the first, the previous page SHALL be shown.

#### Scenario: Confirm delete
- **WHEN** the user chooses to delete a task and confirms in the dialog
- **THEN** the task is deleted in the backend
- **AND** the list is reloaded without it and a confirmation is shown

#### Scenario: Cancel delete
- **WHEN** the user chooses to delete a task and cancels the dialog
- **THEN** no request is sent and the task is still listed

#### Scenario: Last item on a page
- **WHEN** the user deletes the only task on page 2
- **THEN** page 1 is shown

#### Scenario: Delete from the edit page
- **WHEN** the user deletes a task from its edit page and confirms
- **THEN** the task is deleted and the task list is shown

### Requirement: Task views are responsive
The task views SHALL be usable on mobile and desktop widths without horizontal scrolling.

#### Scenario: Desktop list
- **WHEN** the task list is shown at 1280px width
- **THEN** tasks are shown as a table with columns for title, status and due date, and row actions

#### Scenario: Mobile list
- **WHEN** the task list is shown at 375px width
- **THEN** tasks are shown as stacked cards with no horizontal scrolling
- **AND** the filter, pagination and actions remain reachable

#### Scenario: Mobile form
- **WHEN** the task form is shown at 375px width
- **THEN** the form fills the available width with no horizontal scrolling

### Requirement: Task list is the start page
For a signed-in user, the application root and any unknown URL SHALL lead to the task list at `/tasks`. The task list SHALL load and paginate the same way however it is reached.

#### Scenario: Opening the application with a session
- **WHEN** a signed-in user opens `/`
- **THEN** the task list is shown
- **AND** the URL is `/tasks`

#### Scenario: Unknown URL
- **WHEN** a signed-in user opens a URL that matches no page
- **THEN** they are redirected to `/tasks`

#### Scenario: Toolbar title
- **WHEN** a signed-in user selects the application name in the toolbar
- **THEN** the task list is shown

#### Scenario: Login after opening the application
- **WHEN** a user without a session opens `/` and then logs in successfully
- **THEN** the task list is shown at `/tasks`
