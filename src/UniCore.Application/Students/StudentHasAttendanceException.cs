namespace UniCore.Application.Students;

public sealed class StudentHasAttendanceException()
    : Exception("This student has attendance history. Archive the student instead of deleting the record.") { }
