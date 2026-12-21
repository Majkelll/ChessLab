# Spec Delta

## Purpose

Record in game history whether a game was rated and how each player's rating moved.

## ADDED Requirements

### Requirement: Rating in history
The system SHALL store on every archived game whether it was rated and its pool, and on every rated human player their rating before the game and the change. History lists SHALL show the viewer's change and whether the game was rated or casual.

#### Scenario: Rated game in history
- **WHEN** a player who started at 1500 wins a rated game against another person
- **THEN** their history entry is rated in the `Humans` pool with rating before 1500 and a positive change
