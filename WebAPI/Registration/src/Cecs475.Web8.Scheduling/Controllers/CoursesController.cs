using Cecs475.Web8.Scheduling;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;

namespace Cecs475.Scheduling.Web.Controllers {

	public class  RateLimitAttribute : Attribute {
		public int NumberOfRequests { get; set; }
		public RateLimitAttribute(int numberOfRequests, int duration) {
			NumberOfRequests = numberOfRequests;
		}
	}
	public class CatalogCourseDto {
		public int Id { get; set; }
		public required string DepartmentName { get; set; }
		public required string CourseNumber { get; set; }
		public required IEnumerable<int> PrerequisiteCourseIds { get; set; }

		public static CatalogCourseDto From(Model.CatalogCourse course) {
			return new CatalogCourseDto {
				Id = course.Id,
				DepartmentName = course.DepartmentName,
				CourseNumber = course.CourseNumber,
				PrerequisiteCourseIds = course.Prerequisites.Select(c => c.Id)
			};
		}
	}
	[ApiController]
	[Route("api/courses")]
	public class CoursesController : ControllerBase {
		private Data.CatalogContext mContext = new Data.CatalogContext(ApplicationSettings.ConnectionString);

		[HttpGet]
		[RateLimit(100, 1000)]
		public async Task<IEnumerable<CatalogCourseDto>> GetCourses() {
			Console.WriteLine("CoursesController::GetCourses()");
			var courses = await mContext.Courses.Include(c => c.Prerequisites).ToListAsync();
			return courses.Select(CatalogCourseDto.From);
		}

		[HttpGet("{id:int}")]
		public async Task<IActionResult> GetCourse(int id) {
			var course = await mContext.Courses.Include(c => c.Prerequisites).SingleOrDefaultAsync(c => c.Id == id);
			if (course is null) {
				return NotFound();
			}
			return Ok(CatalogCourseDto.From(course));
		}

		[HttpGet("{department:alpha}")]
		[ApiKeyRequired]
		public async Task<IEnumerable<CatalogCourseDto>> GetCoursesForDepartment(string department)
		{
			Console.WriteLine("CoursesController::GetCoursesForDepartment()");
			var courses = await mContext.Courses.Include(c => c.Prerequisites).ToListAsync();
			return courses.Select(CatalogCourseDto.From);
		}
	}
}