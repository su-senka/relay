using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;

namespace Relay.Unit.Domain;

public class AssignmentLevelTests
{
    private static Assignment Create(int level, int? parentId) => Assignment.Create(
        Guid.NewGuid(), "n", "", 2026, level: level, parentId: parentId, categoryId: null,
        dateStarted: default, dateOfExpectedCompletion: default, percentFinished: 0, dateCreated: default);

    [Theory]
    [InlineData("/5/", 0)]
    [InlineData("/5/1/", 1)]
    [InlineData("/5/1/7/", 2)]
    public void Level_FollowsTheHierarchyPath_WhateverWasPassedIn(string path, int expected)
    {
        // Clients used to send 1 for a top-level assignment, the seed 0: the path decides now.
        var a = Create(level: 9, parentId: expected == 0 ? null : 1);

        a.AssignHierarchyPath(HierarchyId.Parse(path));

        a.Level.ShouldBe(expected);
    }
}
