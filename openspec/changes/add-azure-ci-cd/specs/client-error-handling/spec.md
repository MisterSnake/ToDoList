# Spec Delta

## ADDED Requirements

### Requirement: Slow backend calls show a starting notice
When any backend call has not answered after 5 seconds, the application SHALL show a non-blocking notice in the app
shell saying the server is starting and may take up to a minute. The notice SHALL disappear when no backend call has
been waiting 5 seconds or more. The frontend SHALL NOT cancel a call for being slow before 90 seconds.

#### Scenario: Cold start
- **WHEN** a backend call is still waiting after 5 seconds
- **THEN** the starting notice is shown
- **AND** the user can still see the current view

#### Scenario: Call answers
- **WHEN** the slow call answers, successfully or with an error, and no other call has been waiting 5 seconds or more
- **THEN** the starting notice is no longer shown
- **AND** an error answer is handled by the existing error rules

#### Scenario: Fast call
- **WHEN** a backend call answers within 5 seconds
- **THEN** the starting notice is never shown

#### Scenario: Waiting for up to a minute
- **WHEN** a backend call takes 60 seconds to answer
- **THEN** the frontend has not cancelled it and handles its answer normally

#### Scenario: Notice on small screens
- **WHEN** the starting notice is shown on a mobile screen width
- **THEN** it fits the screen and does not hide the view's main actions
